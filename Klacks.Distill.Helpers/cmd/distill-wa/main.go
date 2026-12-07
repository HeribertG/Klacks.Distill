// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Command distill-wa is the WhatsApp helper of Klacks Distill: no arguments, contract lines on stdin/stdout, codes on stderr.
package main

import (
	"context"
	"io"
	"log"
	"log/slog"
	"os"
	"time"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/contract"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/lifetime"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/logsink"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/session"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/storefs"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/wa/adapter"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/wa/walog"
)

const network = "whatsapp"

var checkStore = storefs.Check

func main() {
	if err := lifetime.Prepare(); err != nil {
		os.Exit(session.ExitProtocolFault)
	}
	if lifetime.WatchParent {
		stop := lifetime.Watch(os.Getppid, lifetime.ParentCheckInterval, func() { os.Exit(session.ExitOK) })
		defer stop()
	}
	os.Exit(runWith(os.Stdin, os.Stdout, os.Stderr, newWhatsApp, os.Exit))
}

func newWhatsApp(sink *logsink.Sink) session.Adapter { return adapter.New(sink, time.Now) }

// runWith serves one helper session. stdout carries contract lines only; every other writer the process owns is silenced
// first, because a library writing to the standard logger would write to stderr and one writing to stdout would break the
// contract. slog.SetDefault comes first: it also redirects the standard logger, which log.SetOutput then discards again.
// libsignal, which whatsmeow uses, prints its own errors to stdout unless its logger is replaced.
// exit ends the process when the library is about to send what the helper must never send (the tripwire).
func runWith(stdin io.Reader, stdout, stderr io.Writer, newAdapter func(*logsink.Sink) session.Adapter, exit func(int)) int {
	slog.SetDefault(slog.New(slog.DiscardHandler))
	log.SetOutput(io.Discard)
	walog.SilenceLibsignal()
	sink := logsink.New(stderr, time.Now)
	sink.SetTripwire(func() { exit(session.ExitTripwire) })
	ticker := time.NewTicker(session.HeartbeatInterval)
	defer ticker.Stop()
	library, built := buildFacts()
	cfg := session.Config{
		Hello: contract.HelloLine(network, helperVersion, library, built),
		Now:   time.Now, After: time.After, HeartbeatTicks: ticker.C,
		CheckStore: checkStore, Log: sink,
	}
	return session.New(cfg, newAdapter(sink), contract.NewWriter(stdout)).Run(context.Background(), stdin)
}
