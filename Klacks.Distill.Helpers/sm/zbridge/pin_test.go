// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package zbridge

import (
	"encoding/json"
	"os"
	"os/exec"
	"path/filepath"
	"strings"
	"testing"
)

const (
	libraryModule = "go.mau.fi/mautrix-signal"
	// fieldWindow is how many lines before a Msg call its fields may stand (the longest chain, receiving.go:493-499, is 7 lines).
	fieldWindow = 8
	// sendingRequestSites are the two "Sending WS request" calls of the write loop (web/signalwebsocket.go:590 Warn, :597 Debug).
	sendingRequestSites = 2
)

// librarySource returns the text of one file of the pinned signalmeow package, read from the module cache of the go command.
func librarySource(t *testing.T, rel string) string {
	t.Helper()
	out, err := exec.Command("go", "list", "-m", "-json", libraryModule).Output()
	if err != nil {
		t.Fatalf("go list -m %s: %v", libraryModule, err)
	}
	var mod struct{ Dir string }
	if err := json.Unmarshal(out, &mod); err != nil || mod.Dir == "" {
		t.Fatalf("no module directory for %s (download the module first): %v", libraryModule, err)
	}
	raw, err := os.ReadFile(filepath.Join(mod.Dir, "pkg", "signalmeow", filepath.FromSlash(rel)))
	if err != nil {
		t.Fatal(err)
	}
	return string(raw)
}

func msgCall(message string) string { return `Msg("` + message + `")` }

// sites returns, for every line holding call, the fieldWindow lines up to and including it.
func sites(src, call string) []string {
	lines := strings.Split(src, "\n")
	var out []string
	for i, line := range lines {
		if strings.Contains(line, call) {
			out = append(out, strings.Join(lines[max(0, i-fieldWindow+1):i+1], "\n"))
		}
	}
	return out
}

// TestTheLibraryStillLogsWhatTheBridgeReads pins the log lines the bridge and the tripwire depend on. A pin bump that renames a
// message or a field, or changes a field's type, would make the bridge blind without an error; this test fails first. The
// messages come from the bridge's own constants, so a constant changed without the library fails too.
func TestTheLibraryStillLogsWhatTheBridgeReads(t *testing.T) {
	ws := librarySource(t, "web/signalwebsocket.go")
	requests := sites(ws, msgCall(messageSendingRequest))
	if len(requests) != sendingRequestSites {
		t.Fatalf("%d %q sites in web/signalwebsocket.go, want %d", len(requests), messageSendingRequest, sendingRequestSites)
	}
	for i, site := range requests {
		for _, field := range []string{`Str("request_verb", `, `Str("request_path", `} {
			if !strings.Contains(site, field) {
				t.Errorf("%q site %d has no %s in its %d lines:\n%s", messageSendingRequest, i+1, field, fieldWindow, site)
			}
		}
	}
	for _, message := range []string{messageKeepalive, messageRecovered} {
		if len(sites(ws, msgCall(message))) == 0 {
			t.Errorf("web/signalwebsocket.go no longer logs %q", message)
		}
	}

	receiving := librarySource(t, "receiving.go")
	if !strings.Contains(receiving, `Stringer("sender_name", `) || len(sites(receiving, msgCall(messageDecrypted))) == 0 {
		t.Errorf("receiving.go no longer logs %q with the context field sender_name", messageDecrypted)
	}
	decryption := sites(receiving, msgCall(messageDecryptionError))
	if len(decryption) == 0 {
		t.Errorf("receiving.go no longer logs %q", messageDecryptionError)
	}
	for _, site := range decryption {
		if !strings.Contains(site, `Stringer("sender", `) {
			t.Errorf("%q has no Stringer sender field:\n%s", messageDecryptionError, site)
		}
	}

	client := librarySource(t, "client.go")
	if !strings.Contains(client, `Str("websocket_type", "`+socketAuthed+`")`) {
		t.Errorf("client.go no longer tags the authed socket with websocket_type %q", socketAuthed)
	}
}
