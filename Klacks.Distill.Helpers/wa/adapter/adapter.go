// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package adapter

import (
	"context"
	"database/sql"
	"errors"
	"os"
	"sync"
	"time"

	"go.mau.fi/whatsmeow"
	"go.mau.fi/whatsmeow/store/sqlstore"
	"go.mau.fi/whatsmeow/types"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/contract"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/fifolock"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/ids"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/logsink"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/preview"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/session"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/sqlitestore"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/wa/mapper"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/wa/walog"
)

const (
	unifiedSessionInterval = 24 * time.Hour
	sqliteDialect          = "sqlite3"
	phoneLast2Length       = 2
	unlinkWait             = 10 * time.Second
	forgetWait             = 3 * time.Second
	businessGrace          = 30 * time.Second
	upperProxyVariable     = "HTTPS_PROXY"
	lowerProxyVariable     = "https_proxy"
)

type businessState int

const (
	businessNone businessState = iota
	businessWaiting
	businessRemoving
)

// Adapter is the whatsmeow side of one account. log is the fixed-code sink, now the clock. Its context lives from New to Close:
// no delivery is ever bound to a connection, a link or a command, so a message that waits for its answer is never cut loose.
type Adapter struct {
	log   *logsink.Sink
	now   func() time.Time
	after func(time.Duration) <-chan time.Time
	ctx   context.Context
	stop  context.CancelFunc
	msgs  fifolock.Lock

	removal     sync.Mutex
	mu          sync.Mutex
	business    businessState
	linking     bool
	linkDropped bool

	cli     *whatsmeow.Client
	db      *sql.DB
	events  session.Events
	idKey   []byte
	dir     directory
	own     func() Self
	unlink  func(ctx context.Context) bool
	forget  func(ctx context.Context) error
	runLink func(ctx context.Context, method, phone string)
}

func New(log *logsink.Sink, now func() time.Time) *Adapter {
	ctx, stop := context.WithCancel(context.Background())
	a := &Adapter{log: log, now: now, after: time.After, ctx: ctx, stop: stop}
	a.unlink = a.unlinkDevice
	a.forget = a.forgetDevice
	a.runLink = a.linkDevice
	return a
}

func (a *Adapter) Open(ctx context.Context, p session.StartParams, ev session.Events) (*contract.Self, error) {
	db, err := sqlitestore.Open(p.StorePath, p.StoreKey)
	if err != nil {
		return nil, err
	}
	container := sqlstore.NewWithDB(db, sqliteDialect, walog.New(a.log))
	if err := container.Upgrade(ctx); err != nil {
		_ = db.Close()
		return nil, session.ErrStoreUnreadable
	}
	device, err := container.GetFirstDevice(ctx)
	if err != nil {
		_ = db.Close()
		return nil, session.ErrStoreUnreadable
	}
	setDeviceName(p.DeviceName)
	cli := whatsmeow.NewClient(device, walog.New(a.log))
	cli.SynchronousAck = true
	cli.EnableDecryptedEventBuffer = false
	cli.ManualHistorySyncDownload = true
	cli.AutomaticMessageRerequestFromPhone = false
	cli.UnifiedSessionInterval = unifiedSessionInterval
	cli.SendReportingTokens = false
	cli.UseRetryMessageStore = false
	cli.EnableAutoReconnect = false
	if os.Getenv(upperProxyVariable) == "" && os.Getenv(lowerProxyVariable) == "" {
		cli.SetProxy(nil)
	}
	a.cli, a.db, a.events, a.idKey = cli, db, ev, p.IDKey
	a.own = func() Self { return ownIDs(cli) }
	a.dir = newDirectory(a.ctx, libraryLookups(cli))
	cli.AddEventHandlerWithSuccessStatus(a.handle)
	if device.ID == nil {
		return nil, nil
	}
	own := a.own()
	self := a.makeSelf(own.PN, own.LID, ownName(cli))
	return &self, nil
}

func (a *Adapter) makeSelf(pn, lid types.JID, name string) contract.Self {
	canonical := pn.User
	if !lid.IsEmpty() {
		canonical = lid.User
	}
	last2 := ""
	if n := len(pn.User); n >= phoneLast2Length {
		last2 = pn.User[n-phoneLast2Length:]
	}
	return contract.Self{
		Key: ids.Key(a.idKey, mapper.Network, canonical), Name: preview.Cut(name, contract.MaxLabelRunes), PhoneLast2: last2,
	}
}

// Connect uses Client.Connect, which binds the socket to the client's own background context (whatsmeow 3fe87b2:
// Connect() = ConnectContext(cli.BackgroundEventCtx)); a request context would close the socket when it ends (C1).
// Already connected: nothing is written, the session treats the queue as complete (revision R-I3).
func (a *Adapter) Connect(context.Context) {
	if a.cli == nil || a.cli.IsConnected() {
		return
	}
	if err := a.cli.Connect(); err != nil && !errors.Is(err, whatsmeow.ErrAlreadyConnected) {
		a.events.State(contract.StateUnreachable)
	}
}

func (a *Adapter) Disconnect() { a.cli.Disconnect() }

func (a *Adapter) Unlink(ctx context.Context) bool { return a.unlink(ctx) }

// unlinkDevice logs this device out. Login is asynchronous after the socket is up, and Logout checks only the own id, so it
// first waits until the client is connected and logged in, within the caller's 10 s (I4).
func (a *Adapter) unlinkDevice(ctx context.Context) bool {
	if a.cli == nil || a.cli.Store.ID == nil {
		return false
	}
	if !a.cli.IsConnected() {
		if err := a.cli.Connect(); err != nil && !errors.Is(err, whatsmeow.ErrAlreadyConnected) {
			return false
		}
	}
	deadline, ok := ctx.Deadline()
	if !ok {
		deadline = a.now().Add(unlinkWait)
	}
	if !a.cli.WaitForConnection(time.Until(deadline)) {
		return false
	}
	return a.cli.Logout(ctx) == nil
}

// forgetDevice deletes this device from the local store. It writes nothing to the network: the library's Logout does the same
// after its request, and a business account whose logout failed must not stay stored. Deleting twice is harmless.
func (a *Adapter) forgetDevice(ctx context.Context) error {
	if a.cli == nil || a.cli.Store == nil {
		return nil
	}
	return a.cli.Store.Delete(ctx)
}

// Close ends the adapter's context first, so a handler that still waits for its answer returns, then closes the connection and
// the store. A business account that is still waiting for its removal loses its device here, before the store is closed.
func (a *Adapter) Close() {
	a.stop()
	if a.businessPending() {
		a.forgetLocally()
	}
	a.cli.Disconnect()
	if a.db != nil {
		_ = a.db.Close()
	}
}
