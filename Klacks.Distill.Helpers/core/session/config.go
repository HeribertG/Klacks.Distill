// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Engine timing constants and the Config that wires the engine to the clock, the timers and the store check.

package session

import (
	"time"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/contract"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/logsink"
)

const (
	AckDeadline        = 30 * time.Second
	DrainQuiet         = 5 * time.Second
	UnlinkTimeout      = 10 * time.Second
	ShutdownWait       = 3 * time.Second
	CloseWait          = 3 * time.Second
	HeartbeatInterval  = 60 * time.Second
	RevokedPerMinute   = 300
	AckedIDsRemembered = 4096
)

// Config wires the engine. Hello is written first; CheckStore runs on start before the adapter opens the store.
type Config struct {
	Hello          contract.Hello
	Now            func() time.Time
	After          func(time.Duration) <-chan time.Time
	HeartbeatTicks <-chan time.Time
	CheckStore     func(storePath string) error
	Log            *logsink.Sink
}
