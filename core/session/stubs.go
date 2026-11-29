// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Temporary stand-ins for the connection code of the next task.

package session

import (
	"context"
	"time"

	"github.com/HeribertG/Klacks.Distill.Helpers/core/contract"
)

type drainState struct{ quiet, max <-chan time.Time }

func (s *Session) connect(context.Context, contract.Command) {}
func (s *Session) endDrain(bool)                             {}
func (s *Session) onState(string)                            {}
func (s *Session) onTerminal(terminalEvent) (int, bool)      { return 0, false }
func (d *drainState) delivered()                             {}
func (d *drainState) complete(func(time.Duration) <-chan time.Time) {
}
