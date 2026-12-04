// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Package session is the network-neutral protocol engine of a helper: it reads Distill's commands, drives a network
// adapter and writes the contract's lines.
package session

import (
	"context"
	"errors"
	"time"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/contract"
)

var (
	ErrStoreLocked      = errors.New("store locked")
	ErrStoreUnreadable  = errors.New("store unreadable")
	ErrStoreModeTooWide = errors.New("store mode too wide")
)

// StartParams is what an adapter needs from the start line. The keys live in memory only.
type StartParams struct {
	StorePath  string
	StoreKey   []byte
	IDKey      []byte
	DeviceName string
}

// Adapter is the network side. Every method may block; the engine calls the blocking ones from their own goroutine.
// Link runs until the link ended and must report that with Linked or LinkFailed; the engine cancels ctx on `cancelLink`
// (reason cancelled), the engine's own end also ends it.
type Adapter interface {
	Open(ctx context.Context, p StartParams, events Events) (*contract.Self, error)
	Link(ctx context.Context, method, phone string)
	Connect(ctx context.Context)
	Disconnect()
	Unlink(ctx context.Context) bool
	Close()
}

// Events is how an adapter reports to the engine. Deliver blocks until Distill acked (true) or not (false).
type Events interface {
	Deliver(ctx context.Context, m contract.Message) bool
	Revoked(externalID string, direct bool)
	State(state string)
	Terminal(state string, until time.Time)
	LinkStep(display, data string, expires time.Time)
	Linked(self contract.Self)
	LinkFailed(reason string)
	QueueComplete()
	Traffic(at time.Time)
}
