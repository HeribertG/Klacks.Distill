// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Command distill-sm is the Signal helper of Klacks Distill: no arguments, contract lines on stdin/stdout, codes on stderr.
package main

import (
	"context"
	"io"
	"log"
	"log/slog"
	"os"
	"time"

	"github.com/rs/zerolog"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/contract"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/lifetime"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/logsink"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/session"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/storefs"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/sm/adapter"
)

const (
	network = "signal"

	// exitBuildDefect ends the helper before it reads stdin when zerolog's global level hides Trace lines: the bridge would be
	// blind and the tripwire with it. 0 is a clean end and 3, 4 and 5 are the session's codes; 1 and 2 belong to the Go runtime.
	exitBuildDefect = 6
)

var (
	checkStore = storefs.Check

	// heartbeatTicks returns the engine's heartbeat source and its stop function; a test replaces it to drive the heartbeat.
	heartbeatTicks = func() (<-chan time.Time, func()) {
		ticker := time.NewTicker(session.HeartbeatInterval)
		return ticker.C, ticker.Stop
	}
)

func main() {
	if err := lifetime.Prepare(); err != nil {
		os.Exit(session.ExitProtocolFault)
	}
	if lifetime.WatchParent {
		stop := lifetime.Watch(os.Getppid, lifetime.ParentCheckInterval, func() { os.Exit(session.ExitOK) })
		defer stop()
	}
	os.Exit(runWith(os.Stdin, os.Stdout, os.Stderr, newSignal, os.Exit))
}

func newSignal(sink *logsink.Sink, trip func()) session.Adapter {
	return adapter.New(sink, time.Now, trip)
}

// runWith serves one helper session. stdout carries contract lines only; every other writer the process owns is silenced
// first, because a library writing to the standard logger would write to stderr and one writing to stdout would break the
// contract. slog.SetDefault comes first: it also redirects the standard logger, which log.SetOutput then discards again.
// Signal's Rust logs reach Go through the adapter's SetLogger in Open, so logsink.SilenceLibsignal (the WhatsApp libsignal)
// is not needed. exit ends the process when the library is about to send what the helper must never send (the tripwire); it
// must not return in production; trip blocks if it does (fail closed), and the adapter gets the same function. zerolog's
// global level is only read, never set.
func runWith(stdin io.Reader, stdout, stderr io.Writer, newAdapter func(*logsink.Sink, func()) session.Adapter, exit func(int)) int {
	slog.SetDefault(slog.New(slog.DiscardHandler))
	log.SetOutput(io.Discard)
	sink := logsink.New(stderr, time.Now)
	if zerolog.GlobalLevel() > zerolog.TraceLevel {
		sink.Error(logsink.CodeProtocolError)
		return exitBuildDefect
	}
	trip := func() {
		exit(session.ExitTripwire)
		select {}
	}
	sink.SetTripwire(trip)
	ticks, stopTicks := heartbeatTicks()
	defer stopTicks()
	library, built := buildFacts()
	cfg := session.Config{
		Hello: contract.HelloLine(network, helperVersion, library, built),
		Now:   time.Now, After: time.After, HeartbeatTicks: ticks,
		CheckStore: checkStore, Log: sink,
	}
	return session.New(cfg, newAdapter(sink, trip), contract.NewWriter(stdout)).Run(context.Background(), stdin)
}
