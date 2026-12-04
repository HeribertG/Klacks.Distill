// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package linereader

import (
	"bytes"
	"errors"
	"io"
	"strings"
	"testing"
)

func TestLimitIncludesTheLF(t *testing.T) {
	ok := strings.Repeat("a", 65535) + "\n"
	r := New(strings.NewReader(ok))
	line, err := r.ReadLine()
	if err != nil || len(line) != 65535 {
		t.Fatalf("65,535 bytes + LF must pass: %d %v", len(line), err)
	}
	tooLong := strings.Repeat("a", 65536) + "\n"
	if _, err := New(strings.NewReader(tooLong)).ReadLine(); !errors.Is(err, ErrLineTooLong) {
		t.Fatalf("65,536 bytes + LF must fail: %v", err)
	}
}

func TestLinesAndEOF(t *testing.T) {
	r := New(bytes.NewBufferString("{\"t\":\"status\"}\n{\"t\":\"shutdown\"}\n"))
	for _, want := range []string{`{"t":"status"}`, `{"t":"shutdown"}`} {
		line, err := r.ReadLine()
		if err != nil || string(line) != want {
			t.Fatalf("got %q %v", line, err)
		}
	}
	if _, err := r.ReadLine(); !errors.Is(err, io.EOF) {
		t.Fatalf("want EOF, got %v", err)
	}
}

func TestAPartialLineAtEOFIsEOF(t *testing.T) {
	if _, err := New(strings.NewReader(`{"t":"sta`)).ReadLine(); !errors.Is(err, io.EOF) {
		t.Fatalf("got %v", err)
	}
}
