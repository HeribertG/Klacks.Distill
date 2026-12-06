// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Package adapter is the signalmeow side of one Signal account (session.Adapter). Parameters of New: log is the fixed-code sink,
// now the clock, trip the tripwire that ends the process (exit code session.ExitTripwire); trip must not return in production.
package adapter

import (
	"context"
	"database/sql"
	"errors"
	"sync"
	"sync/atomic"
	"time"

	"github.com/google/uuid"
	"github.com/rs/zerolog"
	"go.mau.fi/mautrix-signal/pkg/signalmeow"
	"go.mau.fi/mautrix-signal/pkg/signalmeow/store"
	"go.mau.fi/mautrix-signal/pkg/signalmeow/types"
	"go.mau.fi/mautrix-signal/pkg/signalmeow/web"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/contract"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/fifolock"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/ids"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/logsink"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/preview"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/session"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/sm/mapper"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/sm/netfilter"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/sm/zbridge"
)

const (
	phoneLast2Length   = 2
	redeliveryInterval = 5 * time.Minute
	connectPoll        = 100 * time.Millisecond
	forgetWait         = 3 * time.Second
	closeWait          = 3 * time.Second
	// livenessWait is how long after the first "connected" of a receive-loop generation the tripwire must have seen an allowed
	// request (the capabilities PUT, sent once per StartReceiveLoops, receiving.go:265-273); otherwise it is blind and the helper
	// ends.
	livenessWait = 30 * time.Second
)

var (
	// errLogLevel ends Open when zerolog's global level hides Trace or Debug lines: the bridge would not see the keepalive, the
	// senders or the outgoing requests, and the tripwire would be blind.
	errLogLevel = errors.New("zerolog global level is above trace")
	errNoClient = errors.New("no client")
)

// Adapter is the signalmeow side of one account. Its context lives from New to Close: no delivery is bound to a connection, a
// link or a command. Lock order: msgs, then conn, then cliMu or restartMu. conn guards the receive loops (running, gen) and is
// held across StopReceiveLoops; cliMu guards only the client pointer and restartMu only the restart schedule, so neither is held
// while waiting. wanted is true while Distill wants a connection; workers counts the adapter's own goroutines (started only
// through spawn); linking is true while a link runs.
type Adapter struct {
	log    *logsink.Sink
	now    func() time.Time
	after  func(time.Duration) <-chan time.Time
	trip   func()
	ctx    context.Context
	stop   context.CancelFunc
	msgs   fifolock.Lock
	buffer *eventBuffer
	recent *zbridge.Recent
	bridge *zbridge.Bridge
	names  *names

	tripMu    sync.Mutex
	seenAllow atomic.Bool
	own       uuid.UUID
	ownDevice int
	unlinking bool

	conn          sync.Mutex
	running       bool
	gen           int
	liveArmed     int
	liveRearm     int
	liveness      time.Duration
	connected     atomic.Bool
	wanted        atomic.Bool
	unlinkPending atomic.Bool
	outdatedSeen  atomic.Bool
	linkOutdated  atomic.Bool
	linking       atomic.Bool
	workersMu     sync.Mutex
	closing       bool
	workers       sync.WaitGroup

	restartMu      sync.Mutex
	lastRestart    time.Time
	restartPending bool

	cliMu  sync.Mutex
	cli    *signalmeow.Client
	device *store.Device

	db         *sql.DB
	container  *store.Container
	events     session.Events
	idKey      []byte
	deviceName string

	startLib    func(ctx context.Context) (chan signalmeow.SignalConnectionStatus, error)
	stopLib     func()
	primaryIdle func() bool
	unlink      func(ctx context.Context) bool
	forget      func(ctx context.Context) error
	runLink     func(ctx context.Context, method, phone string)
}

func New(log *logsink.Sink, now func() time.Time, trip func()) *Adapter {
	ctx, stop := context.WithCancel(context.Background())
	a := &Adapter{
		log: log, now: now, after: time.After, trip: trip, ctx: ctx, stop: stop, liveness: livenessWait,
		buffer: newEventBuffer(), recent: zbridge.NewRecent(now),
	}
	a.bridge = zbridge.New(log, a.onTraffic, a.onRequest, a.recent.Add)
	a.names = newNames(a.libraryLookups(), now)
	a.startLib = a.startClient
	a.stopLib = a.stopClient
	a.primaryIdle = a.clientPrimaryIdle
	a.unlink = a.unlinkDevice
	a.forget = a.forgetDevice
	a.runLink = a.linkDevice
	return a
}

// Open opens the store, installs the HTTP allow-list and the library logger, and adopts the linked device if there is one.
func (a *Adapter) Open(ctx context.Context, p session.StartParams, ev session.Events) (*contract.Self, error) {
	if zerolog.GlobalLevel() > zerolog.TraceLevel {
		return nil, errLogLevel
	}
	db, container, err := openStore(ctx, p.StorePath, p.StoreKey)
	if err != nil {
		return nil, err
	}
	devices, err := container.GetAllDevices(ctx)
	if err != nil || len(devices) > 1 {
		_ = db.Close()
		return nil, session.ErrStoreUnreadable
	}
	a.db, a.container, a.events, a.idKey, a.deviceName = db, container, ev, p.IDKey, p.DeviceName
	installFilters(a.tripwire, a.onHTTPStatus)
	signalmeow.SetLogger(a.bridge.Logger(zerolog.WarnLevel))
	if len(devices) == 0 {
		return nil, nil
	}
	a.adopt(devices[0])
	self := a.makeSelf(ctx)
	return &self, nil
}

// installFilters puts the allow-list in front of both library HTTP clients. Every request outside it is refused before it leaves
// and ends the helper; the chat client's answers go to onStatus (a 499 on a handshake).
func installFilters(onRefused func(), onStatus func(path string, code int)) {
	filter := &netfilter.Filter{
		Base: web.SignalHTTPClient.Transport, Allowed: netfilter.ChatRules(), OnRefused: onRefused, OnStatus: onStatus,
	}
	web.SignalHTTPClient.Transport = filter
	filter = &netfilter.Filter{Base: web.SignalUploadHTTPClient.Transport, Allowed: netfilter.UploadRules(), OnRefused: onRefused}
	web.SignalUploadHTTPClient.Transport = filter
}

// adopt takes a freshly loaded device: the library's load sets the SQL event buffer again every time (F2), so the memory buffer
// is assigned here, after every load. The tripwire learns the own ids before any receive loop starts.
func (a *Adapter) adopt(device *store.Device) {
	buffer := a.buffer
	device.EventBuffer = buffer
	a.tripMu.Lock()
	a.own, a.ownDevice = device.ACI, device.DeviceID
	a.tripMu.Unlock()
	a.cliMu.Lock()
	a.device = device
	a.cli = a.newClient(device)
	a.cliMu.Unlock()
}

func (a *Adapter) newClient(device *store.Device) *signalmeow.Client {
	cli := signalmeow.NewClient(device, a.bridge.Logger(zerolog.WarnLevel), a.handle)
	cli.SyncContactsOnConnect = false
	return cli
}

func (a *Adapter) client() *signalmeow.Client {
	a.cliMu.Lock()
	defer a.cliMu.Unlock()
	return a.cli
}

func (a *Adapter) ownACI() uuid.UUID {
	a.tripMu.Lock()
	defer a.tripMu.Unlock()
	return a.own
}

func (a *Adapter) makeSelf(ctx context.Context) contract.Self {
	a.cliMu.Lock()
	device := a.device
	a.cliMu.Unlock()
	r, _ := a.names.local(ctx, device.ACI)
	name := ownName(r)
	last2 := ""
	if n := len(device.Number); n >= phoneLast2Length && digits(device.Number[n-phoneLast2Length:]) {
		last2 = device.Number[n-phoneLast2Length:]
	}
	return contract.Self{
		Key: ids.Key(a.idKey, mapper.Network, device.ACI.String()), Name: preview.Cut(name, contract.MaxLabelRunes), PhoneLast2: last2,
	}
}

func digits(s string) bool {
	for _, r := range s {
		if r < '0' || r > '9' {
			return false
		}
	}
	return true
}

func (a *Adapter) libraryLookups() lookups {
	return lookups{
		recipient: func(ctx context.Context, aci uuid.UUID) (*types.Recipient, error) {
			a.cliMu.Lock()
			device := a.device
			a.cliMu.Unlock()
			if device == nil {
				return nil, errNoClient
			}
			return device.RecipientStore.LoadAndUpdateRecipient(ctx, aci, uuid.Nil, nil)
		},
		contact: func(ctx context.Context, aci uuid.UUID) (*types.Recipient, error) {
			cli := a.client()
			if cli == nil {
				return nil, errNoClient
			}
			return cli.ContactByACI(ctx, aci)
		},
		group: func(ctx context.Context, groupID string) (string, error) {
			cli := a.client()
			if cli == nil {
				return "", errNoClient
			}
			group, _, err := cli.RetrieveGroupByID(ctx, types.GroupIdentifier(groupID), 0)
			if err != nil || group == nil {
				return "", errors.Join(errNoClient, err)
			}
			return group.Title, nil
		},
	}
}

// tripwire ends the helper: one fixed code, then the injected exit. It runs synchronously on the library goroutine that is about
// to send, so the request never leaves.
func (a *Adapter) tripwire() {
	a.log.Error(logsink.CodeProtocolError)
	a.trip()
}

func (a *Adapter) onTraffic() { a.events.Traffic(a.now()) }

// onRequest judges every outgoing WebSocket request before its frame is written (plan E5). An allowed request is the liveness
// proof of the current generation (checkLiveness).
func (a *Adapter) onRequest(verb, path string) {
	a.tripMu.Lock()
	c := zbridge.Context{Unlinking: a.unlinking, OwnDevice: a.ownDevice, Recent: a.recent.Has}
	if a.own != uuid.Nil {
		c.Own = a.own.String()
	}
	a.tripMu.Unlock()
	switch zbridge.ForbiddenRequest(verb, path, c) {
	case zbridge.Stop:
		a.tripwire()
	case zbridge.Warn:
		a.log.WarnCode(logsink.CodeLibraryWarning)
	case zbridge.Allow:
		a.seenAllow.Store(true)
	}
}

// Close ends the adapter's context first, so a handler waiting for its answer and a pending restart return, then stops the loops,
// waits a bounded time for the adapter's goroutines and closes the store.
func (a *Adapter) Close() {
	a.stop()
	a.wanted.Store(false)
	a.workersMu.Lock()
	a.closing = true
	a.workersMu.Unlock()
	a.conn.Lock()
	a.stopLocked()
	a.conn.Unlock()
	done := make(chan struct{})
	go func() {
		a.workers.Wait()
		close(done)
	}()
	select {
	case <-done:
	case <-time.After(closeWait):
	}
	if a.db != nil {
		_ = a.db.Close()
	}
}
