// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package main

import (
	"context"
	"encoding/json"
	"strings"
	"testing"
	"time"

	"github.com/rs/zerolog"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/contract"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/contracttest"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/logsink"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/session/sessiontest"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/sm/zbridge"
)

const (
	canaryPhone  = "+99900000042"
	canaryDigits = "99900000042"
	canaryText   = "Geheimer Text"
	canaryFirst  = "Anna"
	canaryLast   = "Muster"
	canaryName   = canaryFirst + " " + canaryLast
	canaryGroup  = "Familie"
	pairingCode  = "ABCD-EFGH"
	previewField = "previewSource"
)

func TestNoCanaryReachesStderrAndTheTextStaysInThePreviewField(t *testing.T) {
	fake := &sessiontest.Fake{OnLink: func(f *sessiontest.Fake, method, phone string) {
		if method != contract.LinkCode || phone != canaryPhone {
			t.Errorf("link arrived as %q %q", method, phone)
		}
		f.Events.LinkStep(contract.LinkCode, pairingCode, sessiontest.FixedNow.Add(time.Minute))
		f.Events.Linked(contract.Self{Key: "2X6XV2P3CR47AGJDN44N6BEHER", Name: "Owner", PhoneLast2: "42"})
	}}
	h := startHelper(t, fake)
	h.next()
	h.send(startLine)
	h.next()
	h.send(`{"t":"link","method":"code","phone":"` + canaryPhone + `"}`)
	h.next()
	h.next()

	logThroughTheBridge(h.sink)

	delivered := make(chan bool, 1)
	go func() {
		delivered <- fake.Events.Deliver(context.Background(), contract.Message{
			ExternalID: "O7TBTSPXUPELZV7TGQG6QVAQKE:1764316800123",
			Chat:       contract.Chat{Key: "O7TBTSPXUPELZV7TGQG6QVAQKE", Kind: contract.ChatGroup, Label: canaryGroup},
			Sender:     contract.Sender{Key: "O7TBTSPXUPELZV7TGQG6QVAQKE", Name: canaryName, NameSource: contract.NameContact},
			Context:    contract.ContextMention, SentUTC: "2026-11-28T08:05:00Z", ServerUTC: "2026-11-28T08:05:01Z",
			ContentKind: contract.KindText, PreviewSource: canaryText,
		})
	}()
	message := h.next()
	if message["t"] != "message" || message[previewField] != canaryText {
		t.Fatalf("got %v", message)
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
	for _, secret := range []string{"Geheimer", canaryText, canaryDigits, canaryPhone, canaryFirst, canaryLast, canaryGroup, pairingCode, storeKeyText[:8], "/v1/messages"} {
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
		t.Errorf("the library's warnings and errors must arrive as codes: %v", codes)
	}
	if codes["protocolError"] {
		t.Errorf("the bridge tripped: %s", stderr)
	}

	schema := contracttest.Schema(t, "helper-to-distill.schema.json")
	previews := 0
	for _, line := range strings.Split(strings.TrimSpace(h.stdout.String()), "\n") {
		if err := contracttest.Valid(schema, []byte(line)); err != nil {
			t.Errorf("stdout carries a line that is no contract line: %q (%v)", line, err)
		}
		if strings.Contains(line, canaryDigits) || strings.Contains(line, storeKeyText[:8]) {
			t.Errorf("stdout leaks the phone number or a key: %q", line)
		}
		var m map[string]any
		_ = json.Unmarshal([]byte(line), &m)
		if value, ok := m[previewField]; ok {
			previews++
			delete(m, previewField)
			if value != canaryText {
				t.Errorf("preview %v", value)
			}
		}
		rest, _ := json.Marshal(m)
		if strings.Contains(string(rest), "Geheimer") {
			t.Errorf("the text appears outside the previewSource field: %q", line)
		}
	}
	if previews != 1 {
		t.Fatalf("expected the text in exactly one previewSource field, got %d", previews)
	}
}

// logThroughTheBridge writes lines that carry canaries at every level through the bridge the adapter builds for the library's
// zerolog logger; the callbacks do nothing, so no line trips the helper. Nothing but the fixed codes may reach stderr.
func logThroughTheBridge(sink *logsink.Sink) {
	bridge := zbridge.New(sink, func() {}, func(string, string) {}, func(string) {})
	library := bridge.Logger(zerolog.TraceLevel)
	library.Trace().Str("phone", canaryPhone).Str("text", canaryText).Msg("Sent keepalive " + canaryPhone)
	library.Debug().Str("phone", canaryPhone).Msg("text " + canaryText)
	library.Info().Str("name", canaryName).Msg("chat " + canaryGroup)
	library.Debug().Str("sender_name", canaryName).Str("text", canaryText).Msg("Decrypted message")
	library.Warn().Str("phone", canaryPhone).Str("name", canaryFirst).Msg("failed for " + canaryLast)
	library.Warn().Str("request_verb", "PUT").Str("request_path", "/v1/messages/"+canaryDigits).Msg("Sending WS request")
	library.Error().Str("key", storeKeyText).Str("code", pairingCode).Msg("key " + storeKeyText)
	library.Error().Str("sender", canaryName).Msg("Decryption error with known sender")
}
