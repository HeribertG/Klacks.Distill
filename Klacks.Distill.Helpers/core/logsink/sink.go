// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Package logsink writes the helper's stderr lines {level, code, n?} with fixed codes only, at most 100 per minute.
// Parameters: w is stderr, now the clock.
package logsink

import (
	"encoding/json"
	"io"
	"sync"
	"time"
)

const MaxLinesPerMinute = 100

type Sink struct {
	mu          sync.Mutex
	w           io.Writer
	now         func() time.Time
	level       Level
	windowStart time.Time
	written     int
	trip        func()
}

type line struct {
	Level string `json:"level"`
	Code  Code   `json:"code"`
	N     *int   `json:"n,omitempty"`
}

func New(w io.Writer, now func() time.Time) *Sink { return &Sink{w: w, now: now, level: LevelWarning} }

func (s *Sink) SetLevel(level Level) { s.mu.Lock(); s.level = level; s.mu.Unlock() }

func (s *Sink) Info(code Code)        { s.write(LevelInfo, code, nil) }
func (s *Sink) Warn(code Code, n int) { s.write(LevelWarning, code, &n) }
func (s *Sink) WarnCode(code Code)    { s.write(LevelWarning, code, nil) }
func (s *Sink) Error(code Code)       { s.write(LevelError, code, nil) }

func (s *Sink) write(level Level, code Code, n *int) {
	s.mu.Lock()
	defer s.mu.Unlock()
	if level < s.level {
		return
	}
	now := s.now()
	if now.Sub(s.windowStart) >= time.Minute {
		s.windowStart, s.written = now, 0
	}
	if s.written >= MaxLinesPerMinute {
		return
	}
	s.written++
	body, _ := json.Marshal(line{Level: levelName(level), Code: code, N: n})
	_, _ = s.w.Write(append(body, '\n'))
}

func levelName(level Level) string {
	switch level {
	case LevelError:
		return "error"
	case LevelWarning:
		return "warning"
	default:
		return "info"
	}
}

// SetTripwire installs the function a network side calls when its library is about to send what the helper must never send.
func (s *Sink) SetTripwire(trip func()) {
	s.mu.Lock()
	s.trip = trip
	s.mu.Unlock()
}

// Tripwire returns the function installed by SetTripwire, or nil.
func (s *Sink) Tripwire() func() {
	s.mu.Lock()
	defer s.mu.Unlock()
	return s.trip
}
