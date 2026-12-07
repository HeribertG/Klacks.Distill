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
	"os"
	"strings"
	"sync"
	"testing"
	"time"

	"go.mau.fi/libsignal/logger"
	waBinary "go.mau.fi/whatsmeow/binary"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/contract"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/contracttest"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/logsink"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/session"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/session/sessiontest"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/wa/adapter"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/wa/walog"
)

const (
	wait         = 3 * time.Second
	ownerPhone   = "+99900000042"
	phoneDigits  = "99900000042"
	storeKeyText = "AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8="
	pairingCode  = "ABCD-EFGH"
	senderName   = "Anna Muster"
	previewText  = "Geheimer Text"
	groupLabel   = "Familie"
)

var startLine = `{"t":"start","contract":"1.0","storePath":"/x/store.db","storeKey":"` + storeKeyText + `","idKey":"` + storeKeyText +
	`","deviceName":"Klacks Distill (read-only)","previewEnabled":true,"logLevel":"warning"}`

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
	exits  chan int
}

func startHelper(t *testing.T, fake *sessiontest.Fake) *helperRun {
	t.Helper()
	restoreLoggers(t)
	inR, inW := io.Pipe()
	outR, outW := io.Pipe()
	h := &helperRun{t: t, stdin: inW, lines: make(chan string, 64), done: make(chan int, 1), exits: make(chan int, 4)}
	go func() {
		sc := bufio.NewScanner(outR)
		for sc.Scan() {
			h.stdout.Write([]byte(sc.Text() + "\n"))
			h.lines <- sc.Text()
		}
	}()
	go func() {
		code := runWith(inR, outW, &h.stderr, func(sink *logsink.Sink) session.Adapter {
			h.sink = sink
			return fake
		}, func(code int) { h.exits <- code })
		_ = outW.Close()
		h.done <- code
	}()
	t.Cleanup(func() { _ = inW.Close() })
	return h
}

func restoreLoggers(t *testing.T) {
	t.Helper()
	stdLog, stdSlog, stdCheck := log.Writer(), slog.Default(), checkStore
	checkStore = func(string) error { return nil }
	t.Cleanup(func() {
		slog.SetDefault(stdSlog)
		log.SetOutput(stdLog)
		checkStore = stdCheck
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

func TestNoKeyPhoneNameOrTextReachesStderrAndStdoutHoldsOnlyContractLines(t *testing.T) {
	fake := &sessiontest.Fake{OnLink: func(f *sessiontest.Fake, method, phone string) {
		if method != contract.LinkCode || phone != ownerPhone {
			t.Errorf("link arrived as %q %q", method, phone)
		}
		f.Events.LinkStep(contract.LinkCode, pairingCode, sessiontest.FixedNow.Add(time.Minute))
		f.Events.Linked(contract.Self{Key: "2X6XV2P3CR47AGJDN44N6BEHER", Name: "Owner", PhoneLast2: "42"})
	}}
	h := startHelper(t, fake)
	h.next()
	h.send(startLine)
	h.next()
	h.send(`{"t":"link","method":"code","phone":"` + ownerPhone + `"}`)
	h.next()
	h.next()

	library := walog.New(h.sink)
	library.Warnf("failed for %s with %s", ownerPhone, senderName)
	library.Errorf("key %s code %s", storeKeyText, pairingCode)
	library.Infof("chat %s", groupLabel)
	library.Debugf("text %s", previewText)
	library.Sub("Recv").Debugf("%s", previewText)

	delivered := make(chan bool, 1)
	go func() {
		delivered <- fake.Events.Deliver(context.Background(), contract.Message{
			ExternalID: "O7TBTSPXUPELZV7TGQG6QVAQKE:3EB0A1B2C3D4E5F60001",
			Chat:       contract.Chat{Key: "O7TBTSPXUPELZV7TGQG6QVAQKE", Kind: contract.ChatGroup, Label: groupLabel},
			Sender:     contract.Sender{Key: "O7TBTSPXUPELZV7TGQG6QVAQKE", Name: senderName, NameSource: contract.NameContact},
			Context:    contract.ContextMention, SentUTC: "2026-11-28T08:05:00Z", ServerUTC: "2026-11-28T08:05:01Z",
			ContentKind: contract.KindText, PreviewSource: previewText,
		})
	}()
	if got := h.next(); got["t"] != "message" {
		t.Fatalf("got %v", got)
	}
	h.send(`{"t":"ack","seq":1}`)
	if !<-delivered {
		t.Fatal("the message was not acknowledged")
	}
	h.send(`{"t":"shutdown"}`)
	if got := h.next(); got["t"] != "bye" {
		t.Fatalf("got %v", got)
	}
	if code := h.exit(); code != 0 {
		t.Fatalf("exit %d", code)
	}

	stderr := h.stderr.String()
	for _, secret := range []string{"Anna", "Muster", "Geheimer", phoneDigits, "AAECAwQ", groupLabel, pairingCode, "failed for", "key "} {
		if strings.Contains(stderr, secret) {
			t.Errorf("stderr leaks %q: %s", secret, stderr)
		}
	}
	codes := map[string]bool{}
	for _, line := range strings.Split(strings.TrimSpace(stderr), "\n") {
		var l map[string]any
		if err := json.Unmarshal([]byte(line), &l); err != nil {
			t.Fatalf("stderr carries a line that is no JSON: %q", line)
		}
		for key := range l {
			if key != "level" && key != "code" && key != "n" {
				t.Errorf("stderr field %q is not in the contract: %s", key, line)
			}
		}
		codes[l["code"].(string)] = true
	}
	if !codes["libraryWarning"] || !codes["libraryError"] {
		t.Errorf("the library's warnings must arrive as codes: %v", codes)
	}

	stdout := h.stdout.String()
	schema := contracttest.Schema(t, "helper-to-distill.schema.json")
	for _, line := range strings.Split(strings.TrimSpace(stdout), "\n") {
		if err := contracttest.Valid(schema, []byte(line)); err != nil {
			t.Errorf("stdout carries a line that is no contract line: %q (%v)", line, err)
		}
	}
	for _, secret := range []string{"AAECAwQ", phoneDigits, "failed for", "libraryWarning"} {
		if strings.Contains(stdout, secret) {
			t.Errorf("stdout leaks %q", secret)
		}
	}
}

func TestTheTripwireEndsTheHelperWithExitCodeFive(t *testing.T) {
	var h *helperRun
	fake := &sessiontest.Fake{Self: &contract.Self{Key: "2X6XV2P3CR47AGJDN44N6BEHER", PhoneLast2: "42"}}
	fake.AfterOpen = func(*sessiontest.Fake) {
		node := waBinary.Node{Tag: "presence", Attrs: waBinary.Attrs{"type": "available"}}
		walog.New(h.sink).Sub("Send").Debugf("%s", &node)
	}
	h = startHelper(t, fake)
	h.next()
	h.send(startLine)
	select {
	case code := <-h.exits:
		if code != session.ExitTripwire || session.ExitTripwire != 5 {
			t.Fatalf("exit code %d", code)
		}
	case <-time.After(wait):
		t.Fatal("the tripwire did not end the helper")
	}
	if got := h.stderr.String(); !strings.Contains(got, `"code":"protocolError"`) || strings.Contains(got, "presence") {
		t.Fatalf("stderr %q", got)
	}
}

func TestTheStandardLoggersAreSilenced(t *testing.T) {
	original := logger.Logger
	t.Cleanup(func() { logger.Logger = original })
	logger.Logger = nil
	h := startHelper(t, &sessiontest.Fake{})
	h.next()
	_ = h.stdin.Close()
	if code := h.exit(); code != 0 {
		t.Fatalf("exit %d", code)
	}
	realStdout := os.Stdout
	r, w, err := os.Pipe()
	if err != nil {
		t.Fatal(err)
	}
	os.Stdout = w
	logger.Error("Error deserializing session: ", "secret session bytes")
	os.Stdout = realStdout
	_ = w.Close()
	if leaked, _ := io.ReadAll(r); len(leaked) != 0 {
		t.Fatalf("libsignal's logger wrote to stdout, the contract channel: %q", leaked)
	}
	if log.Writer() != io.Discard {
		t.Fatal("the standard log package must write nowhere: it would write to stderr")
	}
	if slog.Default().Enabled(context.Background(), slog.LevelError) {
		t.Fatal("the default slog logger must be silent")
	}
}

func TestTheProbeGetsHelloAndByeFromTheRealAdapterAndAnEmptyStderr(t *testing.T) {
	restoreLoggers(t)
	var stdout, stderr syncBuffer
	code := runWith(strings.NewReader(`{"t":"shutdown"}`+"\n"), &stdout, &stderr,
		func(sink *logsink.Sink) session.Adapter { return adapter.New(sink, time.Now) }, func(int) {})
	if code != 0 || stderr.String() != "" {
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
	if hello["t"] != "hello" || hello["network"] != "whatsapp" || hello["helperVersion"] != helperVersion {
		t.Fatalf("hello %v", hello)
	}
	if lines[1] != `{"t":"bye"}` {
		t.Fatalf("bye %q", lines[1])
	}
}

func TestBuildFactsNameTheLibraryAndAValidCommitTime(t *testing.T) {
	library, built := buildFacts()
	if !strings.HasPrefix(library, "go.mau.fi/whatsmeow ") || strings.HasSuffix(library, "unknown") {
		t.Fatalf("library %q", library)
	}
	if _, err := time.Parse(time.RFC3339, built); err != nil || contract.FormatUTC(mustParse(t, built)) != built {
		t.Fatalf("built %q", built)
	}
}

func mustParse(t *testing.T, value string) time.Time {
	t.Helper()
	parsed, err := time.Parse(time.RFC3339, value)
	if err != nil {
		t.Fatal(err)
	}
	return parsed
}
