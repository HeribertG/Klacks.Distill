// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// The engine goroutine: it owns all session state, reads commands from stdin and events from the adapter.

package session

import (
	"context"
	"io"
	"time"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/contract"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/fifolock"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/linereader"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/logsink"
)

const (
	ExitOK            = 0
	ExitProtocolFault = 3
	ExitOutputBroken  = 4
	ExitTripwire      = 5

	inboxSize = 16
)

type commandOrError struct {
	cmd contract.Command
	err error
}

// Session is the engine. All fields below are owned by the Run goroutine.
type Session struct {
	cfg     Config
	adapter Adapter
	out     *contract.Writer
	log     *logsink.Sink
	cmds    chan commandOrError
	inbox   chan any
	ops     *opQueue
	gate    fifolock.Lock
	done    chan struct{}

	started     bool
	cancelLink  context.CancelFunc
	self        *contract.Self
	selfOnNext  bool
	preview     bool
	state       string
	until       time.Time
	connected   bool
	lastTraffic time.Time
	seq         int64
	pending     *pending
	drain       *drainState
	acked       *idRing
	revokes     rateWindow
	heartbeat   <-chan time.Time
}

func New(cfg Config, adapter Adapter, out *contract.Writer) *Session {
	log := cfg.Log
	if log == nil {
		log = logsink.New(io.Discard, cfg.Now)
	}
	return &Session{
		cfg: cfg, adapter: adapter, out: out, log: log,
		cmds: make(chan commandOrError), inbox: make(chan any, inboxSize), ops: newOpQueue(),
		done: make(chan struct{}), acked: newIDRing(AckedIDsRemembered),
	}
}

// Run writes hello, then serves until shutdown, unlink, logged out, end of stdin or a protocol fault; returns the exit code.
func (s *Session) Run(ctx context.Context, stdin io.Reader) int {
	ctx, cancel := context.WithCancel(ctx)
	defer cancel()
	defer close(s.done)
	go s.readCommands(stdin)
	go s.runOps()
	if s.write(s.cfg.Hello) != nil {
		return ExitOutputBroken
	}
	for {
		var ackDeadline, quiet, maxWindow <-chan time.Time
		if s.pending != nil {
			ackDeadline = s.pending.deadline
		}
		if s.drain != nil {
			quiet, maxWindow = s.drain.quiet, s.drain.max
		}
		var code int
		var end bool
		select {
		case c := <-s.cmds:
			code, end = s.onCommand(ctx, c)
		case e := <-s.inbox:
			code, end = s.onEvent(ctx, e)
		case <-s.heartbeat:
			s.writeHeartbeat()
		case <-ackDeadline:
			s.onAckDeadline()
		case <-quiet:
			s.endDrain(true)
		case <-maxWindow:
			s.log.WarnCode(logsink.CodeDrainTimeout)
			s.endDrain(true)
		}
		if end {
			if s.started {
				s.runTerminal(s.adapter.Close, CloseWait)
			}
			return code
		}
	}
}

func (s *Session) readCommands(stdin io.Reader) {
	reader := linereader.New(stdin)
	for {
		line, err := reader.ReadLine()
		if err != nil {
			s.post(commandOrError{err: err})
			return
		}
		cmd, derr := contract.DecodeCommand(line)
		if !s.post(commandOrError{cmd: cmd, err: derr}) {
			return
		}
	}
}

func (s *Session) post(v commandOrError) bool {
	select {
	case s.cmds <- v:
		return true
	case <-s.done:
		return false
	}
}

func (s *Session) write(v any) error {
	if err := s.out.Write(v); err != nil {
		s.log.WarnCode(logsink.CodeProtocolError)
		return err
	}
	return nil
}

func (s *Session) writeState() {
	var until string
	if s.state == contract.StateTempBanned && !s.until.IsZero() {
		until = contract.FormatUTC(s.until)
	}
	var self *contract.Self
	if s.selfOnNext {
		self, s.selfOnNext = s.self, false
	}
	_ = s.write(contract.StateLine(s.state, until, self))
}

func (s *Session) answerState() {
	s.selfOnNext = s.self != nil
	s.writeState()
}

func (s *Session) writeHeartbeat() {
	var last string
	if !s.lastTraffic.IsZero() {
		last = contract.FormatUTC(s.lastTraffic)
	}
	_ = s.write(contract.HeartbeatLine(s.connected, last))
}
