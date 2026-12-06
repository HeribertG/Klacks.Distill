// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package zbridge

import (
	"bytes"
	"strings"
	"sync"
	"testing"
	"time"

	"github.com/rs/zerolog"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/logsink"
)

const (
	authedSocket   = "authed"
	unauthedSocket = "unauthed"
	senderUUID     = "6f1c2d3e-aaaa-bbbb-cccc-0123456789ab"
	secretPhone    = "+41791234567"
	secretRawData  = "c2VjcmV0LXJhdy1kYXRh"
	secretPath     = "/v1/messages/6f1c2d3e-secret"
	secretText     = "secret message text"
	requestVerb    = "PUT"
	requestPath    = "/v1/messages/6f1c2d3e-aaaa"
)

type probe struct {
	traffic int
	ws      [][2]string
	seen    []string
}

func newBridge(t *testing.T) (*Bridge, *probe, *bytes.Buffer) {
	t.Helper()
	var out bytes.Buffer
	sink := logsink.New(&out, func() time.Time { return time.Unix(1700000000, 0) })
	p := &probe{}
	b := New(sink, func() { p.traffic++ }, func(verb, path string) { p.ws = append(p.ws, [2]string{verb, path}) },
		func(id string) { p.seen = append(p.seen, id) })
	return b, p, &out
}

func traceLogger(b *Bridge) zerolog.Logger { return b.Logger(zerolog.TraceLevel) }

func socketLogger(b *Bridge, socket string) zerolog.Logger {
	return traceLogger(b).With().Str("websocket_type", socket).Logger()
}

func TestKeepaliveOnTheAuthedSocketCountsAsTraffic(t *testing.T) {
	b, p, out := newBridge(t)
	l := socketLogger(b, authedSocket)
	l.Trace().Msg("Sent keepalive")
	if p.traffic != 1 || out.Len() != 0 {
		t.Fatalf("traffic = %d, sink = %q; want 1 and empty", p.traffic, out.String())
	}
}

func TestKeepaliveOnTheUnauthedSocketIsNotTraffic(t *testing.T) {
	b, p, out := newBridge(t)
	l := socketLogger(b, unauthedSocket)
	l.Trace().Msg("Sent keepalive")
	l.Debug().Msg("Recovered from ping error")
	if p.traffic != 0 || out.Len() != 0 {
		t.Fatalf("traffic = %d, sink = %q; want 0 and empty", p.traffic, out.String())
	}
}

func TestRecoveredFromPingErrorOnTheAuthedSocketCountsAsTraffic(t *testing.T) {
	b, p, _ := newBridge(t)
	l := socketLogger(b, authedSocket)
	l.Debug().Msg("Recovered from ping error")
	if p.traffic != 1 {
		t.Fatalf("traffic = %d, want 1", p.traffic)
	}
}

func TestOtherLinesAreNotTraffic(t *testing.T) {
	b, p, _ := newBridge(t)
	l := socketLogger(b, authedSocket)
	l.Debug().Msg("Something else")
	l.Trace().Msg("Sent keepalive again")
	if p.traffic != 0 {
		t.Fatalf("traffic = %d, want 0", p.traffic)
	}
}

func TestWSRequestIsForwardedWithVerbAndPathOnBothSockets(t *testing.T) {
	b, p, out := newBridge(t)
	for _, socket := range []string{authedSocket, unauthedSocket} {
		l := socketLogger(b, socket)
		l.Debug().Str("request_verb", requestVerb).Str("request_path", requestPath).Msg("Sending WS request")
	}
	if len(p.ws) != 2 || p.ws[0] != [2]string{requestVerb, requestPath} || p.ws[1] != p.ws[0] {
		t.Fatalf("ws calls = %v", p.ws)
	}
	if out.Len() != 0 {
		t.Fatalf("sink = %q, want empty", out.String())
	}
}

func TestSlowWSRequestIsForwardedAndWritesTheLibraryWarning(t *testing.T) {
	b, p, out := newBridge(t)
	l := socketLogger(b, authedSocket)
	l.Warn().Str("request_verb", requestVerb).Str("request_path", requestPath).Msg("Sending WS request")
	if len(p.ws) != 1 || p.ws[0] != [2]string{requestVerb, requestPath} {
		t.Fatalf("ws calls = %v", p.ws)
	}
	want := `{"level":"warning","code":"libraryWarning"}` + "\n"
	if out.String() != want {
		t.Fatalf("sink = %q, want %q", out.String(), want)
	}
}

func TestOddlyTypedFieldsKeepTheLevelCodeAndTriggerNoCallback(t *testing.T) {
	b, p, out := newBridge(t)
	l := traceLogger(b)
	l.Error().Int("sender", 42).Msg("Decryption error with known sender")
	if p.traffic != 0 || len(p.ws) != 0 || len(p.seen) != 0 {
		t.Fatalf("traffic=%d ws=%v seen=%v, want no callback", p.traffic, p.ws, p.seen)
	}
	want := `{"level":"error","code":"libraryError"}` + "\n"
	if out.String() != want {
		t.Fatalf("sink = %q, want %q", out.String(), want)
	}
}

// A "Sending WS request" line the bridge cannot decode (a routing field of another type) or that lacks the verb or path must reach
// ws with empty values, which the tripwire stops; it must never pass unseen.
func TestAnUnreadableWSRequestLineReachesWSWithEmptyValues(t *testing.T) {
	cases := map[string]func(l zerolog.Logger){
		"path of another type": func(l zerolog.Logger) {
			l.Debug().Str("request_verb", requestVerb).Int("request_path", 5).Msg("Sending WS request")
		},
		"verb of another type": func(l zerolog.Logger) {
			l.Debug().Int("request_verb", 5).Str("request_path", requestPath).Msg("Sending WS request")
		},
		"unrelated field of another type": func(l zerolog.Logger) {
			l.Debug().Str("request_verb", requestVerb).Str("request_path", requestPath).Int("sender", 1).Msg("Sending WS request")
		},
		"socket type of another type": func(l zerolog.Logger) {
			l.Debug().Int("websocket_type", 1).Str("request_verb", requestVerb).Str("request_path", requestPath).Msg("Sending WS request")
		},
	}
	for name, write := range cases {
		t.Run(name, func(t *testing.T) {
			b, p, _ := newBridge(t)
			write(traceLogger(b))
			if len(p.ws) != 1 || p.ws[0] != [2]string{"", ""} {
				t.Fatalf("ws calls = %v, want one with empty verb and path", p.ws)
			}
			if ForbiddenRequest(p.ws[0][0], p.ws[0][1], Context{Own: ownACI}) != Stop {
				t.Fatal("the tripwire lets an unreadable request pass")
			}
		})
	}
}

func TestAWSRequestLineWithoutVerbOrPathIsStopped(t *testing.T) {
	cases := map[string]func(l zerolog.Logger){
		"no verb": func(l zerolog.Logger) { l.Debug().Str("request_path", requestPath).Msg("Sending WS request") },
		"no path": func(l zerolog.Logger) { l.Debug().Str("request_verb", requestVerb).Msg("Sending WS request") },
		"renamed fields": func(l zerolog.Logger) {
			l.Debug().Str("verb", requestVerb).Str("path", requestPath).Msg("Sending WS request")
		},
		"no field at all": func(l zerolog.Logger) { l.Warn().Msg("Sending WS request") },
	}
	for name, write := range cases {
		t.Run(name, func(t *testing.T) {
			b, p, _ := newBridge(t)
			write(traceLogger(b))
			if len(p.ws) != 1 {
				t.Fatalf("ws calls = %v, want one", p.ws)
			}
			if ForbiddenRequest(p.ws[0][0], p.ws[0][1], Context{Own: ownACI}) != Stop {
				t.Fatalf("verdict for %v is not Stop", p.ws[0])
			}
		})
	}
}

func TestALineThatDoesNotDecodeIsJudgedByItsRawBytes(t *testing.T) {
	for _, raw := range []string{
		`{"level":"debug","message":5,"note":"Sending WS request"}`,
		`{"level":"debug","message":"Sending WS request","request_path":`,
		`not json Sending WS request`,
	} {
		b, p, _ := newBridge(t)
		if n, err := b.Write([]byte(raw)); err != nil || n != len(raw) {
			t.Fatalf("Write(%q) = (%d, %v)", raw, n, err)
		}
		if len(p.ws) != 1 || p.ws[0] != [2]string{"", ""} {
			t.Fatalf("%q: ws calls = %v, want one with empty verb and path", raw, p.ws)
		}
	}
	b, p, _ := newBridge(t)
	_, _ = b.Write([]byte(`{"level":"debug","message":5}`))
	if len(p.ws) != 0 {
		t.Fatalf("an undecodable line without the message text reached ws: %v", p.ws)
	}
}

func TestAnUnreadableLineOfAnotherMessageTriggersNoWS(t *testing.T) {
	b, p, _ := newBridge(t)
	l := traceLogger(b)
	l.Debug().Int("request_path", 5).Msg("Received WS request")
	if len(p.ws) != 0 {
		t.Fatalf("ws calls = %v, want none", p.ws)
	}
}

func TestConcurrentWritesAreSafe(t *testing.T) {
	const (
		goroutines = 8
		perRoutine = 50
	)
	var out bytes.Buffer
	var outMu sync.Mutex
	sink := logsink.New(writerFunc(func(p []byte) (int, error) {
		outMu.Lock()
		defer outMu.Unlock()
		return out.Write(p)
	}), func() time.Time { return time.Unix(1700000000, 0) })
	var mu sync.Mutex
	var traffic, ws, seen int
	b := New(sink,
		func() { mu.Lock(); traffic++; mu.Unlock() },
		func(_, _ string) { mu.Lock(); ws++; mu.Unlock() },
		func(string) { mu.Lock(); seen++; mu.Unlock() })
	l := b.Logger(zerolog.TraceLevel)
	authed := l.With().Str("websocket_type", authedSocket).Logger()
	var wg sync.WaitGroup
	for i := 0; i < goroutines; i++ {
		wg.Add(1)
		go func() {
			defer wg.Done()
			for j := 0; j < perRoutine; j++ {
				authed.Trace().Msg("Sent keepalive")
				l.Debug().Str("request_verb", requestVerb).Str("request_path", requestPath).Msg("Sending WS request")
				l.Debug().Str("sender_name", senderUUID).Msg("Decrypted message")
				l.Warn().Msg(secretText)
			}
		}()
	}
	wg.Wait()
	want := goroutines * perRoutine
	if traffic != want || ws != want || seen != want {
		t.Fatalf("traffic=%d ws=%d seen=%d, want %d each", traffic, ws, seen, want)
	}
	outMu.Lock()
	defer outMu.Unlock()
	if out.Len() == 0 {
		t.Fatal("no warning line was written")
	}
}

type writerFunc func(p []byte) (int, error)

func (f writerFunc) Write(p []byte) (int, error) { return f(p) }

func TestDecryptedMessageReportsTheSender(t *testing.T) {
	b, p, out := newBridge(t)
	l := traceLogger(b)
	l.Debug().Str("sender_name", senderUUID).Str("sender_e164", secretPhone).Msg("Decrypted message")
	if len(p.seen) != 1 || p.seen[0] != senderUUID {
		t.Fatalf("seen = %v", p.seen)
	}
	if out.Len() != 0 {
		t.Fatalf("sink = %q, want empty", out.String())
	}
}

func TestDecryptedMessageWithoutSenderNameReportsNothing(t *testing.T) {
	b, p, _ := newBridge(t)
	l := traceLogger(b)
	l.Debug().Msg("Decrypted message")
	if len(p.seen) != 0 {
		t.Fatalf("seen = %v, want none", p.seen)
	}
}

func TestDecryptionErrorWithKnownSenderReportsTheSenderAndTheLibraryError(t *testing.T) {
	b, p, out := newBridge(t)
	l := traceLogger(b)
	l.Error().Str("sender", senderUUID).Msg("Decryption error with known sender")
	if len(p.seen) != 1 || p.seen[0] != senderUUID {
		t.Fatalf("seen = %v", p.seen)
	}
	want := `{"level":"error","code":"libraryError"}` + "\n"
	if out.String() != want {
		t.Fatalf("sink = %q, want %q", out.String(), want)
	}
}

func TestDecryptionErrorWithoutSenderReportsNoSender(t *testing.T) {
	b, p, _ := newBridge(t)
	l := traceLogger(b)
	l.Error().Msg("Decryption error with known sender")
	if len(p.seen) != 0 {
		t.Fatalf("seen = %v, want none", p.seen)
	}
}

func TestWarnWritesTheFixedLibraryWarningLine(t *testing.T) {
	b, _, out := newBridge(t)
	l := traceLogger(b)
	l.Warn().Str("sender_e164", secretPhone).Msg(secretText)
	want := `{"level":"warning","code":"libraryWarning"}` + "\n"
	if out.String() != want {
		t.Fatalf("sink = %q, want %q", out.String(), want)
	}
}

func TestErrorFatalAndPanicWriteTheFixedLibraryErrorLine(t *testing.T) {
	for _, level := range []zerolog.Level{zerolog.ErrorLevel, zerolog.FatalLevel, zerolog.PanicLevel} {
		b, _, out := newBridge(t)
		l := traceLogger(b)
		l.WithLevel(level).Str("raw_data", secretRawData).Msg(secretText)
		want := `{"level":"error","code":"libraryError"}` + "\n"
		if out.String() != want {
			t.Fatalf("level %s: sink = %q, want %q", level, out.String(), want)
		}
	}
}

func TestTraceDebugAndInfoNeverReachTheSinkAndNoFieldContentDoes(t *testing.T) {
	b, _, out := newBridge(t)
	l := traceLogger(b)
	l.Trace().Str("raw_data", secretRawData).Msg(secretText)
	l.Debug().Str("sender_e164", secretPhone).Str("request_path", secretPath).Msg("Sending WS request")
	l.Info().Str("sender_e164", secretPhone).Msg(secretText)
	l.Warn().Str("raw_data", secretRawData).Str("sender_e164", secretPhone).Str("request_path", secretPath).Msg(secretText)
	l.Error().Str("raw_data", secretRawData).Str("sender", secretPhone).Msg(secretText)
	for _, secret := range []string{secretRawData, secretPhone, secretPath, secretText} {
		if strings.Contains(out.String(), secret) {
			t.Fatalf("sink contains %q: %q", secret, out.String())
		}
	}
	if lines := strings.Count(out.String(), "\n"); lines != 2 {
		t.Fatalf("sink lines = %d, want 2 (one warning, one error): %q", lines, out.String())
	}
}

func TestMutatingTheInputAfterWriteChangesNothingLater(t *testing.T) {
	b, p, out := newBridge(t)
	line := []byte(`{"level":"debug","sender_name":"` + senderUUID + `","message":"Decrypted message"}` + "\n")
	n, err := b.Write(line)
	if err != nil || n != len(line) {
		t.Fatalf("Write = (%d, %v), want (%d, nil)", n, err, len(line))
	}
	for i := range line {
		line[i] = 'X'
	}
	if len(p.seen) != 1 || p.seen[0] != senderUUID {
		t.Fatalf("seen = %q: the stored id aliases the caller's buffer", p.seen)
	}
	if out.Len() != 0 {
		t.Fatalf("sink = %q", out.String())
	}
}

func TestMalformedLinesDoNothing(t *testing.T) {
	b, p, out := newBridge(t)
	for _, raw := range []string{"", "not json", `{"level":`, `{"level":5}`, `[]`} {
		n, err := b.Write([]byte(raw))
		if err != nil || n != len(raw) {
			t.Fatalf("Write(%q) = (%d, %v)", raw, n, err)
		}
	}
	if p.traffic != 0 || len(p.ws) != 0 || len(p.seen) != 0 || out.Len() != 0 {
		t.Fatalf("traffic=%d ws=%v seen=%v sink=%q", p.traffic, p.ws, p.seen, out.String())
	}
}

func TestLoggerHonoursTheRequestedLevel(t *testing.T) {
	b, p, _ := newBridge(t)
	l := b.Logger(zerolog.InfoLevel).With().Str("websocket_type", authedSocket).Logger()
	l.Trace().Msg("Sent keepalive")
	if p.traffic != 0 {
		t.Fatalf("traffic = %d: the logger must drop trace lines at info level", p.traffic)
	}
}
