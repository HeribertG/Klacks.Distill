// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package logsink

import (
	"bytes"
	"strings"
	"testing"
	"time"
)

func TestOnlyFixedCodesAndNoText(t *testing.T) {
	var out bytes.Buffer
	now := time.Date(2026, 11, 28, 8, 0, 0, 0, time.UTC)
	s := New(&out, func() time.Time { return now })
	s.SetLevel(LevelWarning)
	s.Warn(CodeAckTimeout, 1)
	s.Info(CodeStarted)
	bridge := s.WhatsAppLogger()
	bridge.Warnf("failed for +4915112345678 text %s", "secret message")
	bridge.Errorf("boom %v", "key AAECAwQ")
	got := out.String()
	want := "{\"level\":\"warning\",\"code\":\"ackTimeout\",\"n\":1}\n{\"level\":\"warning\",\"code\":\"libraryWarning\"}\n{\"level\":\"error\",\"code\":\"libraryError\"}\n"
	if got != want {
		t.Fatalf("got %q", got)
	}
	for _, secret := range []string{"4915112345678", "secret", "AAECAwQ"} {
		if strings.Contains(got, secret) {
			t.Fatalf("leaked %s", secret)
		}
	}
}

func TestAtMost100LinesPerMinute(t *testing.T) {
	var out bytes.Buffer
	now := time.Date(2026, 11, 28, 8, 0, 0, 0, time.UTC)
	s := New(&out, func() time.Time { return now })
	for i := 0; i < 150; i++ {
		s.Warn(CodeProtocolError, i)
	}
	if lines := strings.Count(out.String(), "\n"); lines != MaxLinesPerMinute {
		t.Fatalf("got %d lines", lines)
	}
	now = now.Add(time.Minute)
	s.Warn(CodeProtocolError, 0)
	if lines := strings.Count(out.String(), "\n"); lines != MaxLinesPerMinute+1 {
		t.Fatal("a new minute must allow lines again")
	}
}
