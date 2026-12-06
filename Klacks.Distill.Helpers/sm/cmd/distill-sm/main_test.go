// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package main

import (
	"bufio"
	"bytes"
	"context"
	"encoding/json"
	"io"
	"log"
	"log/slog"
	"reflect"
	"strings"
	"sync"
	"testing"
	"time"

	"github.com/rs/zerolog"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/contract"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/contracttest"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/logsink"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/session"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/session/sessiontest"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/sm/adapter"
)

const (
	wait            = 3 * time.Second
	settle          = 100 * time.Millisecond
	storeKeyText    = "AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8="
	stayLines       = 8
	heartbeatTypeID = "heartbeat"
	helloTypeID     = "hello"
)

var startLine = `{"t":"start","contract":"1.0","storePath":"/x/store.db","storeKey":"` + storeKeyText + `","idKey":"` + storeKeyText +
	`","deviceName":"Klacks Distill (read-only)","previewEnabled":true,"logLevel":"warning"}`

var owner = &contract.Self{Key: "2X6XV2P3CR47AGJDN44N6BEHER", Name: "Owner", PhoneLast2: "42"}

type syncBuffer struct {
	mu  sync.Mutex
	buf bytes.Buffer
}

func (b *syncBuffer) Write(p []byte) (int, error) {
	b.mu.Lock()
	defer b.mu.Unlock()
	return b.buf.Write(p)
}

func (b *syncBuffer) String() string {
	b.mu.Lock()
	defer b.mu.Unlock()
	return b.buf.String()
}

type helperRun struct {
	t      *testing.T
	stdin  *io.PipeWriter
	lines  chan string
	stdout syncBuffer
	stderr syncBuffer
	done   chan int
	sink   *logsink.Sink
	trip   func()
	exits  chan int
	ticks  chan time.Time
}

func startHelper(t *testing.T, fake *sessiontest.Fake) *helperRun {
	t.Helper()
	h := &helperRun{t: t, lines: make(chan string, 64), done: make(chan int, 1), exits: make(chan int, 4), ticks: make(chan time.Time)}
	restoreGlobals(t, h.ticks)
	inR, inW := io.Pipe()
	outR, outW := io.Pipe()
	h.stdin = inW
	go func() {
		sc := bufio.NewScanner(outR)
		for sc.Scan() {
			h.stdout.Write([]byte(sc.Text() + "\n"))
			h.lines <- sc.Text()
		}
	}()
	go func() {
		code := runWith(inR, outW, &h.stderr, func(sink *logsink.Sink, trip func()) session.Adapter {
			h.sink, h.trip = sink, trip
			return fake
		}, func(code int) { h.exits <- code })
		_ = outW.Close()
		h.done <- code
	}()
	t.Cleanup(func() { _ = inW.Close() })
	return h
}

func restoreGlobals(t *testing.T, ticks chan time.Time) {
	t.Helper()
	stdLog, stdSlog, stdCheck, stdTicks := log.Writer(), slog.Default(), checkStore, heartbeatTicks
	checkStore = func(string) error { return nil }
	heartbeatTicks = func() (<-chan time.Time, func()) { return ticks, func() {} }
	t.Cleanup(func() {
		slog.SetDefault(stdSlog)
		log.SetOutput(stdLog)
		checkStore = stdCheck
		heartbeatTicks = stdTicks
	})
}

func (h *helperRun) send(line string) {
	h.t.Helper()
	if _, err := h.stdin.Write([]byte(line + "\n")); err != nil {
		h.t.Fatalf("write: %v", err)
	}
}

func (h *helperRun) next() map[string]any {
	h.t.Helper()
	select {
	case line := <-h.lines:
		var m map[string]any
		if err := json.Unmarshal([]byte(line), &m); err != nil {
			h.t.Fatalf("stdout carries a line that is no JSON: %q", line)
		}
		return m
	case <-time.After(wait):
		h.t.Fatal("no helper line")
		return nil
	}
}

func (h *helperRun) tick() {
	h.t.Helper()
	select {
	case h.ticks <- time.Now():
	case <-time.After(wait):
		h.t.Fatal("the engine did not take the heartbeat tick")
	}
}

func (h *helperRun) exit() int {
	h.t.Helper()
	select {
	case code := <-h.done:
		return code
	case <-time.After(wait):
		h.t.Fatal("the helper did not exit")
		return -1
	}
}

func at(s string) time.Time {
	v, _ := time.Parse(time.RFC3339, s)
	return v
}

// replay plays a fixture through the real runWith: every helper line must equal the fixture's and be valid. The hello line
// carries this build's library version and commit time, so only those two values differ from the fixture.
func replay(t *testing.T, name string, fake *sessiontest.Fake, limit int) {
	t.Helper()
	toDistill := contracttest.Schema(t, "helper-to-distill.schema.json")
	steps := contracttest.Load(t, name)
	if limit > 0 {
		steps = steps[:limit]
	}
	h := startHelper(t, fake)
	for i, step := range steps {
		if step.From == "distill" {
			h.send(string(step.Msg))
			continue
		}
		kind := contracttest.Type(step.Msg)
		if kind == heartbeatTypeID {
			h.tick()
		}
		got := h.next()
		var want map[string]any
		_ = json.Unmarshal(step.Msg, &want)
		if kind == helloTypeID {
			got = sameBuild(t, got, want)
		}
		raw, _ := json.Marshal(got)
		if err := contracttest.Valid(toDistill, raw); err != nil {
			t.Fatalf("%s line %d: the helper wrote an invalid line %s: %v", name, i+1, raw, err)
		}
		if !reflect.DeepEqual(got, want) {
			t.Fatalf("%s line %d:\n got  %s\n want %s", name, i+1, raw, step.Msg)
		}
		if kind == heartbeatTypeID {
			fake.Release(heartbeatTypeID)
		}
	}
	if limit == 0 && contracttest.Type(steps[len(steps)-1].Msg) == "bye" {
		if code := h.exit(); code != session.ExitOK {
			t.Fatalf("%s: exit %d", name, code)
		}
		select {
		case extra := <-h.lines:
			t.Fatalf("%s: a line after bye: %s", name, extra)
		case <-time.After(settle):
		}
	}
}

func sameBuild(t *testing.T, got, want map[string]any) map[string]any {
	t.Helper()
	library, _ := got["libraryVersion"].(string)
	built, _ := got["builtUtc"].(string)
	if !strings.HasPrefix(library, libraryModule+" ") {
		t.Fatalf("libraryVersion %q", library)
	}
	if _, err := time.Parse(time.RFC3339, built); err != nil {
		t.Fatalf("builtUtc %q", built)
	}
	got["libraryVersion"], got["builtUtc"] = want["libraryVersion"], want["builtUtc"]
	return got
}

func TestGoldenLinkExpiredThroughTheRealRunWith(t *testing.T) {
	replay(t, "link-expired.jsonl", &sessiontest.Fake{OnLink: func(f *sessiontest.Fake, _, _ string) {
		f.Events.LinkStep("qr", "fixture-sgnl-link-not-real", at("2026-11-28T08:02:00Z"))
		f.Events.LinkFailed(contract.LinkExpired)
	}}, 0)
}

func TestGoldenSignalStayHeartbeatThroughTheRealRunWith(t *testing.T) {
	var msgs []contract.Message
	for _, s := range contracttest.Load(t, "signal-stay-heartbeat.jsonl") {
		if s.From == "helper" && contracttest.Type(s.Msg) == "message" {
			var m contract.Message
			_ = json.Unmarshal(s.Msg, &m)
			m.T, m.Seq = "", 0
			msgs = append(msgs, m)
		}
	}
	replay(t, "signal-stay-heartbeat.jsonl", &sessiontest.Fake{Self: owner, OnConnect: func(f *sessiontest.Fake) {
		f.Events.Traffic(at("2026-11-28T08:00:30Z"))
		f.Events.State(contract.StateConnected)
		<-f.Gate(heartbeatTypeID)
		f.Events.Deliver(context.Background(), msgs[0])
	}}, stayLines)
}

func TestShutdownBeforeStartIsAnsweredWithByeAndExitZero(t *testing.T) {
	h := startHelper(t, &sessiontest.Fake{})
	if got := h.next(); got["t"] != helloTypeID || got["network"] != network {
		t.Fatalf("hello %v", got)
	}
	h.send(`{"t":"shutdown"}`)
	if got := h.next(); got["t"] != "bye" {
		t.Fatalf("got %v", got)
	}
	if code := h.exit(); code != session.ExitOK {
		t.Fatalf("exit %d", code)
	}
}

func TestTheProbeGetsHelloAndByeFromTheRealAdapterAndAnEmptyStderr(t *testing.T) {
	restoreGlobals(t, make(chan time.Time))
	var stdout, stderr syncBuffer
	code := runWith(strings.NewReader(`{"t":"shutdown"}`+"\n"), &stdout, &stderr,
		func(sink *logsink.Sink, trip func()) session.Adapter { return adapter.New(sink, time.Now, trip) }, func(int) {})
	if code != session.ExitOK || stderr.String() != "" {
		t.Fatalf("exit %d, stderr %q", code, stderr.String())
	}
	lines := strings.Split(strings.TrimSpace(stdout.String()), "\n")
	if len(lines) != 2 {
		t.Fatalf("stdout %q", stdout.String())
	}
	schema := contracttest.Schema(t, "helper-to-distill.schema.json")
	for _, line := range lines {
		if err := contracttest.Valid(schema, []byte(line)); err != nil {
			t.Errorf("%q: %v", line, err)
		}
	}
	var hello map[string]any
	_ = json.Unmarshal([]byte(lines[0]), &hello)
	if hello["t"] != helloTypeID || hello["network"] != "signal" || hello["helperVersion"] != helperVersion {
		t.Fatalf("hello %v", hello)
	}
	if lines[1] != `{"t":"bye"}` {
		t.Fatalf("bye %q", lines[1])
	}
}

func TestTheTripFunctionOfTheAdapterFactoryExitsWithCodeFive(t *testing.T) {
	h := startHelper(t, &sessiontest.Fake{})
	h.next()
	go h.trip()
	expectTripExit(t, h)
}

func TestTheSinkTripwireExitsWithCodeFive(t *testing.T) {
	h := startHelper(t, &sessiontest.Fake{})
	h.next()
	go h.sink.WhatsAppLogger().Sub("Send").Debugf("%s", `<presence type="available"/>`)
	expectTripExit(t, h)
}

func expectTripExit(t *testing.T, h *helperRun) {
	t.Helper()
	select {
	case code := <-h.exits:
		if code != session.ExitTripwire || session.ExitTripwire != 5 {
			t.Fatalf("exit code %d", code)
		}
	case <-time.After(wait):
		t.Fatal("the tripwire did not end the helper")
	}
}

func TestTheStandardLoggersAreSilencedAfterRunWith(t *testing.T) {
	h := startHelper(t, &sessiontest.Fake{})
	h.next()
	_ = h.stdin.Close()
	if code := h.exit(); code != session.ExitOK {
		t.Fatalf("exit %d", code)
	}
	if log.Writer() != io.Discard {
		t.Fatal("the standard log package must write nowhere: it would write to stderr")
	}
	if slog.Default().Enabled(context.Background(), slog.LevelError) {
		t.Fatal("the default slog logger must be silent")
	}
}

func TestAZerologLevelAboveTraceEndsTheHelperBeforeItReadsStdin(t *testing.T) {
	restoreGlobals(t, make(chan time.Time))
	level := zerolog.GlobalLevel()
	zerolog.SetGlobalLevel(zerolog.DebugLevel)
	t.Cleanup(func() { zerolog.SetGlobalLevel(level) })
	var stdout, stderr syncBuffer
	built := false
	code := runWith(failingReader{t}, &stdout, &stderr, func(*logsink.Sink, func()) session.Adapter {
		built = true
		return &sessiontest.Fake{}
	}, func(int) {})
	if code != exitBuildDefect || exitBuildDefect == session.ExitOK || exitBuildDefect == session.ExitProtocolFault ||
		exitBuildDefect == session.ExitOutputBroken || exitBuildDefect == session.ExitTripwire {
		t.Fatalf("exit %d", code)
	}
	if built || stdout.String() != "" || strings.Count(stderr.String(), "\n") != 1 || !strings.Contains(stderr.String(), `"code":"protocolError"`) {
		t.Fatalf("built %v, stdout %q, stderr %q", built, stdout.String(), stderr.String())
	}
}

type failingReader struct{ t *testing.T }

func (r failingReader) Read([]byte) (int, error) {
	r.t.Error("stdin was read")
	return 0, io.EOF
}

func TestBuildFactsNameTheLibraryAndAValidCommitTime(t *testing.T) {
	library, built := buildFacts()
	if !strings.HasPrefix(library, libraryModule+" ") || strings.HasSuffix(library, "unknown") {
		t.Fatalf("library %q", library)
	}
	parsed, err := time.Parse(time.RFC3339, built)
	if err != nil || contract.FormatUTC(parsed) != built {
		t.Fatalf("built %q", built)
	}
}
