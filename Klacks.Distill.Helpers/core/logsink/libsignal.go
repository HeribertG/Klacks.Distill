// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package logsink

import "go.mau.fi/libsignal/logger"

// silentSignalLogger drops everything libsignal (the pure-Go protocol library under whatsmeow) wants to log.
type silentSignalLogger struct{}

func (silentSignalLogger) Debug(string, string)   {}
func (silentSignalLogger) Info(string, string)    {}
func (silentSignalLogger) Warning(string, string) {}
func (silentSignalLogger) Error(string, string)   {}
func (silentSignalLogger) Configure(string)       {}

// SilenceLibsignal replaces libsignal's default logger, which prints Info, Warning and Error lines with fmt.Println to stdout:
// the contract channel, and its messages carry the library's error text.
func SilenceLibsignal() {
	var silent logger.Loggable = silentSignalLogger{}
	logger.Setup(&silent)
}
