// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package logsink

import waLog "go.mau.fi/whatsmeow/util/log"

// waBridge turns whatsmeow's log calls into fixed codes; the message text and its arguments are dropped unread.
type waBridge struct{ s *Sink }

func (s *Sink) WhatsAppLogger() waLog.Logger { return waBridge{s: s} }

func (b waBridge) Warnf(string, ...any)    { b.s.WarnCode(CodeLibraryWarning) }
func (b waBridge) Errorf(string, ...any)   { b.s.Error(CodeLibraryError) }
func (b waBridge) Infof(string, ...any)    {}
func (b waBridge) Debugf(string, ...any)   {}
func (b waBridge) Sub(string) waLog.Logger { return b }
