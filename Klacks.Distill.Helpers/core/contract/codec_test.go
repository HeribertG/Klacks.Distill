// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package contract

import (
	"bytes"
	"encoding/json"
	"errors"
	"strings"
	"testing"
	"time"

	fixtures "github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/contract"
)

func TestFormatUTCHasWholeSecondsAndZ(t *testing.T) {
	local := time.Date(2026, 11, 28, 9, 5, 1, 987654321, time.FixedZone("CET", 3600))
	if got := FormatUTC(local); got != "2026-11-28T08:05:01Z" {
		t.Fatalf("got %s", got)
	}
}

func TestDecodeCommand(t *testing.T) {
	cases := []struct {
		name string
		line string
		want error
		t    string
	}{
		{"start", `{"t":"start","contract":"1.0","storePath":"/x/store.db","storeKey":"AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8=","idKey":"AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8=","deviceName":"Klacks Distill (read-only)","previewEnabled":true,"logLevel":"warning"}`, nil, "start"},
		{"unknown verb", `{"t":"markRead"}`, ErrUnknownCommand, ""},
		{"send verb", `{"t":"send","to":"X","text":"hello"}`, ErrUnknownCommand, ""},
		{"short key", `{"t":"start","contract":"1.0","storePath":"/x","storeKey":"AAEC","idKey":"AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8=","deviceName":"d","previewEnabled":true,"logLevel":"warning"}`, ErrBadCommand, ""},
		{"major 2", `{"t":"start","contract":"2.0","storePath":"/x","storeKey":"AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8=","idKey":"AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8=","deviceName":"d","previewEnabled":true,"logLevel":"warning"}`, ErrBadCommand, ""},
		{"info level refused", `{"t":"start","contract":"1.0","storePath":"/x","storeKey":"AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8=","idKey":"AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8=","deviceName":"d","previewEnabled":true,"logLevel":"info"}`, ErrBadCommand, ""},
		{"code without phone", `{"t":"link","method":"code"}`, ErrBadCommand, ""},
		{"code with phone", `{"t":"link","method":"code","phone":"+41790000042"}`, nil, "link"},
		{"drain default", `{"t":"connect","mode":"drain"}`, nil, "connect"},
		{"drain too long", `{"t":"connect","mode":"drain","maxSeconds":601}`, ErrBadCommand, ""},
		{"ack zero", `{"t":"ack","seq":0}`, ErrBadCommand, ""},
		{"nack reason", `{"t":"nack","seq":1,"reason":"later"}`, ErrBadCommand, ""},
		{"no t", `{"seq":1}`, ErrBadCommand, ""},
		{"not json", `hello`, ErrBadCommand, ""},
		{"unknown field ignored", `{"t":"status","extra":1}`, nil, "status"},
	}
	for _, c := range cases {
		t.Run(c.name, func(t *testing.T) {
			cmd, err := DecodeCommand([]byte(c.line))
			if !errors.Is(err, c.want) {
				t.Fatalf("err = %v, want %v", err, c.want)
			}
			if err == nil && cmd.T != c.t {
				t.Fatalf("t = %s", cmd.T)
			}
		})
	}
}

func TestDrainWithoutMaxSecondsUses90(t *testing.T) {
	cmd, err := DecodeCommand([]byte(`{"t":"connect","mode":"drain"}`))
	if err != nil || cmd.MaxSeconds != DefaultDrainSeconds {
		t.Fatalf("got %d, %v", cmd.MaxSeconds, err)
	}
}

func TestTheInvalidDistillFixturesAreRefused(t *testing.T) {
	for name, want := range map[string]error{
		"distill.mark-read.json":       ErrUnknownCommand,
		"distill.send-verb.json":       ErrUnknownCommand,
		"distill.start-short-key.json": ErrBadCommand,
	} {
		line, err := fixtures.Files.ReadFile("helper-contract/invalid/" + name)
		if err != nil {
			t.Fatal(err)
		}
		if _, err := DecodeCommand(bytes.TrimSpace(line)); !errors.Is(err, want) {
			t.Errorf("%s: %v", name, err)
		}
	}
}

func TestWriterRefusesALineOverTheLimit(t *testing.T) {
	var out bytes.Buffer
	w := NewWriter(&out)
	big := LinkStepLine("qr", strings.Repeat("x", MaxLineBytes), "2026-11-28T08:00:00Z")
	if err := w.Write(big); !errors.Is(err, ErrLineTooLong) {
		t.Fatalf("got %v", err)
	}
	if out.Len() != 0 {
		t.Fatal("nothing may be written")
	}
}

func TestWriterWritesOneObjectPerLine(t *testing.T) {
	var out bytes.Buffer
	w := NewWriter(&out)
	if err := w.Write(ByeLine()); err != nil {
		t.Fatal(err)
	}
	if out.String() != "{\"t\":\"bye\"}\n" {
		t.Fatalf("got %q", out.String())
	}
	var decoded map[string]any
	if err := json.Unmarshal(bytes.TrimSpace(out.Bytes()), &decoded); err != nil {
		t.Fatal(err)
	}
}
