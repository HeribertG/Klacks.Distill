// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package contract

import (
	"strings"
	"testing"
)

func validMessage() Message {
	return Message{
		T: TypeMessage, Seq: 1, ExternalID: "O7TBTSPXUPELZV7TGQG6QVAQKE:3EB0A1B2C3D4E5F60001",
		Chat:    Chat{Key: "O7TBTSPXUPELZV7TGQG6QVAQKE", Kind: ChatDirect, Label: "Anna"},
		Sender:  Sender{Key: "O7TBTSPXUPELZV7TGQG6QVAQKE", Name: "Anna", NameSource: NameContact},
		Context: ContextDirect, SentUTC: "2026-11-28T08:05:00Z", ServerUTC: "2026-11-28T08:05:01Z",
		ContentKind: KindText, PreviewSource: "Kommst du morgen?",
	}
}

func TestValidateMessage(t *testing.T) {
	cases := []struct {
		name   string
		mutate func(*Message)
		ok     bool
	}{
		{"valid", func(m *Message) {}, true},
		{"signal timestamp id", func(m *Message) { m.ExternalID = "SSLHIOV4ISQZB4A3Y6JF22AHMD:1764316800123" }, true},
		{"phone jid in id", func(m *Message) { m.ExternalID = "4915112345678@s.whatsapp.net:3EB0A1" }, false},
		{"id of 65 chars", func(m *Message) { m.ExternalID = "O7TBTSPXUPELZV7TGQG6QVAQKE:" + strings.Repeat("A", 65) }, false},
		{"group context direct", func(m *Message) { m.Chat.Kind = ChatGroup }, false},
		{"mention in direct", func(m *Message) { m.Context = ContextMention }, false},
		{"from me", func(m *Message) { m.Flags.FromMe = true }, false},
		{"label 201 runes", func(m *Message) { m.Chat.Label = strings.Repeat("ä", 201) }, false},
		{"label 200 runes", func(m *Message) { m.Chat.Label = strings.Repeat("ä", 200) }, true},
		{"preview 601 runes", func(m *Message) { m.PreviewSource = strings.Repeat("ü", 601) }, false},
		{"bad name source", func(m *Message) { m.Sender.NameSource = "guess" }, false},
		{"bad kind", func(m *Message) { m.ContentKind = "gif" }, false},
		{"bad time", func(m *Message) { m.SentUTC = "2026-11-28T08:05:00.123456789Z" }, false},
		{"lower case key", func(m *Message) { m.Sender.Key = "o7tbtspxupelzv7tgqg6qvaqke" }, false},
	}
	for _, c := range cases {
		t.Run(c.name, func(t *testing.T) {
			m := validMessage()
			c.mutate(&m)
			if err := ValidateMessage(m); (err == nil) != c.ok {
				t.Fatalf("ok=%v err=%v", c.ok, err)
			}
		})
	}
}
