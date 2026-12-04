// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Command handling of the engine: before start only start and shutdown are served, afterwards every verb of the contract.

package session

import (
	"context"
	"errors"
	"time"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/contract"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/linereader"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/logsink"
)

func (s *Session) onCommand(ctx context.Context, c commandOrError) (int, bool) {
	switch {
	case c.err == nil:
	case errors.Is(c.err, linereader.ErrLineTooLong):
		s.log.WarnCode(logsink.CodeProtocolError)
		return ExitProtocolFault, true
	case errors.Is(c.err, contract.ErrUnknownCommand):
		_ = s.write(contract.ErrorLine(contract.ErrCodeUnknownCommand))
		return 0, false
	case errors.Is(c.err, contract.ErrBadCommand):
		_ = s.write(contract.ErrorLine(contract.ErrCodeBadCommand))
		return 0, false
	default:
		s.failPending()
		return ExitOK, true
	}
	cmd := c.cmd
	if !s.started {
		switch cmd.T {
		case contract.CmdStart:
			s.start(ctx, cmd)
		case contract.CmdShutdown:
			_ = s.write(contract.ByeLine())
			return ExitOK, true
		default:
			_ = s.write(contract.ErrorLine(contract.ErrCodeNotStarted))
		}
		return 0, false
	}
	return s.onStartedCommand(ctx, cmd)
}

func (s *Session) start(ctx context.Context, cmd contract.Command) {
	if cmd.LogLevel == contract.LogError {
		s.log.SetLevel(logsink.LevelError)
	}
	if err := s.cfg.CheckStore(cmd.StorePath); err != nil {
		_ = s.write(contract.ErrorLine(contract.ErrCodeStoreModeTooWide))
		return
	}
	self, err := s.adapter.Open(ctx, StartParams{StorePath: cmd.StorePath, StoreKey: cmd.StoreKey, IDKey: cmd.IDKey, DeviceName: cmd.DeviceName}, eventSink{s})
	switch {
	case errors.Is(err, ErrStoreLocked):
		_ = s.write(contract.ErrorLine(contract.ErrCodeStoreLocked))
		return
	case errors.Is(err, ErrStoreUnreadable):
		_ = s.write(contract.ErrorLine(contract.ErrCodeStoreUnreadable))
		return
	case errors.Is(err, ErrStoreModeTooWide):
		_ = s.write(contract.ErrorLine(contract.ErrCodeStoreModeTooWide))
		return
	case err != nil:
		s.log.WarnCode(logsink.CodeStoreError)
		_ = s.write(contract.ErrorLine(contract.ErrCodeInternal))
		return
	}
	s.started, s.self, s.preview = true, self, *cmd.PreviewEnabled
	s.heartbeat = s.cfg.HeartbeatTicks
	s.state = contract.StateIdle
	if self == nil {
		s.state = contract.StateNotLinked
	}
	s.log.Info(logsink.CodeStoreOpened)
	s.answerState()
}

func (s *Session) onStartedCommand(ctx context.Context, cmd contract.Command) (int, bool) {
	switch cmd.T {
	case contract.CmdStart:
		_ = s.write(contract.ErrorLine(contract.ErrCodeBadCommand))
	case contract.CmdLink:
		if s.self != nil || s.cancelLink != nil {
			_ = s.write(contract.ErrorLine(contract.ErrCodeBadCommand))
			break
		}
		s.log.Info(logsink.CodeLinkStarted)
		linkCtx, cancel := context.WithCancel(ctx)
		s.cancelLink = cancel
		go s.adapter.Link(linkCtx, cmd.Method, cmd.Phone)
	case contract.CmdCancelLink:
		if s.cancelLink != nil {
			s.cancelLink()
		}
	case contract.CmdConnect:
		s.connect(ctx, cmd)
	case contract.CmdDisconnect:
		s.drain = nil
		s.connected = false
		s.ops.push(opDisconnect, s.adapter.Disconnect)
	case contract.CmdAck, contract.CmdNack:
		s.resolve(cmd)
	case contract.CmdConfigure:
		s.preview = *cmd.PreviewEnabled
	case contract.CmdStatus:
		s.answerState()
	case contract.CmdUnlink:
		return s.unlink(ctx)
	case contract.CmdShutdown:
		s.failPending()
		s.drain = nil
		s.runTerminal(s.adapter.Disconnect, ShutdownWait)
		_ = s.write(contract.ByeLine())
		return ExitOK, true
	}
	return 0, false
}

func (s *Session) unlink(ctx context.Context) (int, bool) {
	s.failPending()
	s.drain = nil
	result := make(chan bool, 1)
	done := make(chan struct{})
	s.ops.pushUnlink(func() {
		unlinkCtx, cancel := context.WithTimeout(ctx, UnlinkTimeout)
		defer cancel()
		result <- s.adapter.Unlink(unlinkCtx)
	}, done)
	confirmed := false
	if s.waitFor(done, UnlinkTimeout+time.Second) {
		confirmed = <-result
	}
	s.log.Info(logsink.CodeUnlinked)
	_ = s.write(contract.UnlinkedLine(confirmed))
	_ = s.write(contract.ByeLine())
	return ExitOK, true
}
