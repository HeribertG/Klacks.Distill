// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package logsink

import (
	"errors"
	"io"
	"os"
	"testing"

	"go.mau.fi/libsignal/logger"
)

// captureStdout swaps os.Stdout for a pipe; the returned function restores it and returns what was written.
func captureStdout(t *testing.T) func() string {
	t.Helper()
	original := os.Stdout
	r, w, err := os.Pipe()
	if err != nil {
		t.Fatal(err)
	}
	os.Stdout = w
	t.Cleanup(func() { os.Stdout = original })
	return func() string {
		os.Stdout = original
		_ = w.Close()
		out, _ := io.ReadAll(r)
		return string(out)
	}
}

func TestTheSignalProtocolLibraryWritesNothingToStdout(t *testing.T) {
	read := captureStdout(t)
	SilenceLibsignal()
	logger.Error("Error deserializing session: ", errors.New("secret session bytes"))
	logger.Warning("secret warning")
	logger.Info("secret info")
	logger.Debug("secret debug")
	if got := read(); got != "" {
		t.Fatalf("libsignal's default logger printed to stdout, which is the contract channel: %q", got)
	}
}
