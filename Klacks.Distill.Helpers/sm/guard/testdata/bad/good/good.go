// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Package good holds every use of the Signal library the guard must accept, each allow-listed name and field once.
package good

import (
	"context"
	"database/sql"
	"net/http"
	"time"

	"github.com/google/uuid"
	"github.com/rs/zerolog"
	"go.mau.fi/mautrix-signal/pkg/signalmeow"
	"go.mau.fi/mautrix-signal/pkg/signalmeow/events"
	"go.mau.fi/mautrix-signal/pkg/signalmeow/store"
	"go.mau.fi/mautrix-signal/pkg/signalmeow/types"
	"go.mau.fi/mautrix-signal/pkg/signalmeow/web"
	"go.mau.fi/util/dbutil"
)

// memBuffer and netFilter stand in for the helper's own eventBuffer and netfilter.Filter, the only types AllowedFieldValues lets
// into the library's EventBuffer and Transport fields (the tests point the rules at these two).
type memBuffer struct{}

func (*memBuffer) GetBufferedEvent(context.Context, [32]byte) (*store.BufferedEvent, error) {
	return nil, nil
}

func (*memBuffer) PutBufferedEvent(context.Context, [32]byte, []byte, uint64) error { return nil }

func (*memBuffer) ClearBufferedEventPlaintext(context.Context, [32]byte) error { return nil }

func (*memBuffer) DeleteBufferedEventsOlderThan(context.Context, time.Time) error { return nil }

// memEvent stands in for membuffer.Event: the values of the only literal of store.BufferedEvent the guard allows.
type memEvent struct {
	Plaintext       []byte
	ServerTimestamp uint64
	Inserted        time.Time
}

func buffered(event memEvent) *store.BufferedEvent {
	return &store.BufferedEvent{
		Plaintext:       event.Plaintext,
		ServerTimestamp: event.ServerTimestamp,
		InsertTimestamp: event.Inserted.UnixMilli(),
	}
}

type netFilter struct{}

func (*netFilter) RoundTrip(*http.Request) (*http.Response, error) { return nil, http.ErrNotSupported }

func start(ctx context.Context, db *sql.DB, buffer *memBuffer, filter *netFilter) *signalmeow.Client {
	signalmeow.SetLogger(zerolog.Nop())
	wrapped, _ := dbutil.NewWithDB(db, "sqlite3")
	container := store.NewStore(wrapped, dbutil.NoopLogger)
	_ = container.Upgrade(ctx)
	_, _ = container.GetAllDevices(ctx)
	device, _ := container.DeviceByACI(ctx, uuid.Nil)
	device.EventBuffer = buffer
	web.SignalHTTPClient.Transport = filter
	web.SignalUploadHTTPClient.Transport = filter
	cli := signalmeow.NewClient(device, zerolog.Nop(), func(evt events.SignalEvent) bool {
		_, ok := evt.(*events.ChatEvent)
		return ok
	})
	cli.SyncContactsOnConnect = false
	_, _ = cli.StartReceiveLoops(ctx)
	_ = cli.AuthedWS.PrimaryDeviceIdle()
	_ = cli.StopReceiveLoops()
	return cli
}

func read(ctx context.Context, cli *signalmeow.Client, gid types.GroupIdentifier) {
	_, _ = cli.Store.RecipientStore.LoadAndUpdateRecipient(ctx, uuid.Nil, uuid.Nil, nil)
	_, _ = cli.ContactByACI(ctx, uuid.Nil)
	_, _, _ = cli.RetrieveGroupByID(ctx, gid, 0)
}

type Adapter struct{}

func (*Adapter) linkDevice(ctx context.Context, container *store.Container) {
	_ = signalmeow.PerformProvisioning(ctx, container, "Distill", false)
}

func (*Adapter) unlinkDevice(ctx context.Context, cli *signalmeow.Client) {
	_ = cli.Unlink(ctx)
}

func (*Adapter) forgetDevice(ctx context.Context, cli *signalmeow.Client, container *store.Container, data *store.DeviceData) {
	_ = cli.ClearKeysAndDisconnect(ctx)
	_ = container.DeleteDevice(ctx, data)
}

func continueAfterTheScan(r signalmeow.ProvisioningResponse) {
	if r.AllowContinue != nil {
		r.AllowContinue()
		(r.AllowContinue)()
		defer r.AllowContinue()
	}
}
