// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Drain and stay connections, state changes and the terminal states (outdated, banned, keys in use, logged out).

package session

import (
	"context"
	"time"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/contract"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/logsink"
)

type drainState struct {
	count     int
	completed bool
	quiet     <-chan time.Time
	max       <-chan time.Time
	after     func(time.Duration) <-chan time.Time
}

func (d *drainState) delivered() {
	d.count++
	if d.completed {
		d.quiet = d.after(DrainQuiet)
	}
}

func (d *drainState) complete(after func(time.Duration) <-chan time.Time) {
	d.completed = true
	d.quiet = after(DrainQuiet)
}

func isTerminal(state string) bool {
	switch state {
	case contract.StateOutdated, contract.StateTempBanned, contract.StateKeysInUse, contract.StateLoggedOut:
		return true
	}
	return false
}

func (s *Session) connect(ctx context.Context, cmd contract.Command) {
	if s.self == nil || isTerminal(s.state) {
		s.writeState()
		if cmd.Mode == contract.ModeDrain {
			_ = s.write(contract.DrainedLine(0, false))
		}
		return
	}
	if cmd.Mode == contract.ModeDrain {
		s.drain = &drainState{after: s.cfg.After, max: s.cfg.After(time.Duration(cmd.MaxSeconds) * time.Second)}
		if s.connected {
			s.drain.complete(s.cfg.After)
		}
	}
	s.ops.push(opConnect, func() { s.adapter.Connect(ctx) })
}

func (s *Session) endDrain(write bool) {
	if s.drain == nil {
		return
	}
	d := s.drain
	s.drain = nil
	s.connected = false
	s.ops.push(opDisconnect, s.adapter.Disconnect)
	if !write {
		return
	}
	if d.completed {
		s.log.Info(logsink.CodeDrainCompleted)
	}
	_ = s.write(contract.DrainedLine(d.count, d.completed))
	if !isTerminal(s.state) {
		s.state = contract.StateIdle
		s.writeState()
	}
}

func (s *Session) onState(state string) {
	if isTerminal(s.state) {
		return
	}
	s.state = state
	switch state {
	case contract.StateConnected:
		s.connected = true
		s.log.Info(logsink.CodeConnected)
	case contract.StateIdle, contract.StateUnreachable:
		s.connected = false
	case contract.StatePrimaryIdle:
		s.log.WarnCode(logsink.CodePrimaryIdle)
	}
	s.writeState()
}

func (s *Session) onTerminal(e terminalEvent) (int, bool) {
	s.state, s.until, s.connected = e.state, e.until, false
	s.writeState()
	switch e.state {
	case contract.StateLoggedOut:
		s.log.WarnCode(logsink.CodeLoggedOut)
		s.failPending()
		s.drain = nil
		_ = s.write(contract.ByeLine())
		return ExitOK, true
	case contract.StateKeysInUse:
		s.log.Error(logsink.CodeKeysInUse)
		s.failPending()
		s.endDrain(false)
	case contract.StateOutdated:
		s.log.Error(logsink.CodeOutdated)
		s.endDrain(true)
	case contract.StateTempBanned:
		s.log.WarnCode(logsink.CodeTempBanned)
		s.endDrain(true)
	}
	return 0, false
}
