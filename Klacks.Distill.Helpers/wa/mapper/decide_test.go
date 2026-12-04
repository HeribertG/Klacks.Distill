// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package mapper

import (
	"bytes"
	"testing"
	"time"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/contract"
)

var idKey = bytes.Repeat([]byte{1}, 32)

func base() View {
	return View{
		ChatCanonical: "4915112345678", ChatServer: ServerUser, SenderCanonical: "4915112345678",
		MessageID: "3EB0A1B2C3D4E5F60001", Sent: time.Date(2026, 11, 28, 8, 5, 0, 0, time.UTC),
		Received: time.Date(2026, 11, 28, 8, 5, 1, 0, time.UTC), Text: "Kommst du morgen?", Kind: contract.KindText,
		ContactName: "Anna",
	}
}

func TestDecide(t *testing.T) {
	cases := []struct {
		name    string
		mutate  func(*View)
		deliver bool
		context string
		check   func(t *testing.T, m contract.Message)
	}{
		{"direct", func(v *View) {}, true, contract.ContextDirect, func(t *testing.T, m contract.Message) {
			if m.PreviewSource != "Kommst du morgen?" || m.Sender.Name != "Anna" || m.Sender.NameSource != "contact" || m.Chat.Label != "Anna" {
				t.Fatalf("%+v", m)
			}
		}},
		{"from me", func(v *View) { v.FromMe = true }, false, "", nil},
		{"status", func(v *View) { v.ChatServer = ServerBroadcast; v.ChatCanonical = "status" }, false, "", nil},
		{"newsletter", func(v *View) { v.ChatServer = ServerNewsletter }, false, "", nil},
		{"reaction or protocol", func(v *View) { v.Kind = "" }, false, "", nil},
		{"group chatter", func(v *View) { v.ChatServer = ServerGroup; v.GroupLabel = "Verein" }, false, "", nil},
		{"group mention", func(v *View) { v.ChatServer = ServerGroup; v.MentionsSelf = true; v.GroupLabel = "Verein" }, true, contract.ContextMention, func(t *testing.T, m contract.Message) {
			if m.Chat.Kind != "group" || m.Chat.Label != "Verein" {
				t.Fatalf("%+v", m)
			}
		}},
		{"group reply", func(v *View) { v.ChatServer = ServerGroup; v.RepliesToSelf = true }, true, contract.ContextReply, nil},
		{"mention wins over reply", func(v *View) { v.ChatServer = ServerGroup; v.RepliesToSelf = true; v.MentionsSelf = true }, true, contract.ContextMention, nil},
		{"everyone mention does not count", func(v *View) { v.ChatServer = ServerGroup; v.GroupMentioned = true }, false, "", nil},
		{"everyone mention in a direct chat is a direct message", func(v *View) { v.GroupMentioned = true }, true, contract.ContextDirect, nil},
		{"disappearing", func(v *View) { v.Disappearing = true }, true, contract.ContextDirect, func(t *testing.T, m contract.Message) {
			if m.PreviewSource != "" || m.ContentKind != "other" || !m.Flags.Disappearing {
				t.Fatalf("%+v", m)
			}
		}},
		{"view once photo", func(v *View) { v.ViewOnce = true; v.Kind = contract.KindPhoto }, true, contract.ContextDirect, func(t *testing.T, m contract.Message) {
			if m.PreviewSource != "" || m.ContentKind != "other" || !m.Flags.ViewOnce {
				t.Fatalf("%+v", m)
			}
		}},
		{"restricted keeps kind", func(v *View) { v.Restricted = true; v.Kind = contract.KindPhoto }, true, contract.ContextDirect, func(t *testing.T, m contract.Message) {
			if m.PreviewSource != "" || m.ContentKind != "photo" || !m.Flags.Restricted {
				t.Fatalf("%+v", m)
			}
		}},
		{"push name fallback", func(v *View) { v.ContactName = ""; v.PushName = "Anni" }, true, contract.ContextDirect, func(t *testing.T, m contract.Message) {
			if m.Sender.Name != "Anni" || m.Sender.NameSource != "push" {
				t.Fatalf("%+v", m)
			}
		}},
		{"business name last", func(v *View) { v.ContactName = ""; v.BusinessName = "Praxis Muster" }, true, contract.ContextDirect, func(t *testing.T, m contract.Message) {
			if m.Sender.Name != "Praxis Muster" || m.Sender.NameSource != "business" {
				t.Fatalf("%+v", m)
			}
		}},
		{"phone number as name is dropped", func(v *View) { v.ContactName = ""; v.PushName = "+49 151 12345678" }, true, contract.ContextDirect, func(t *testing.T, m contract.Message) {
			if m.Sender.Name != "" || m.Sender.NameSource != "none" || m.Chat.Label != "" {
				t.Fatalf("%+v", m)
			}
		}},
		{"bad message id", func(v *View) { v.MessageID = "3EB0-A1" }, false, "", nil},
		{"bot", func(v *View) { v.SenderIsBot = true }, true, contract.ContextDirect, func(t *testing.T, m contract.Message) {
			if !m.Sender.IsBot {
				t.Fatal("isBot")
			}
		}},
		{"long text is cut to the preview limit", func(v *View) {
			v.Text = string(bytes.Repeat([]byte("ä"), contract.MaxPreviewRunes+50))
		}, true, contract.ContextDirect, func(t *testing.T, m contract.Message) {
			if got := len([]rune(m.PreviewSource)); got != contract.MaxPreviewRunes {
				t.Fatalf("preview has %d code points", got)
			}
		}},
	}
	for _, c := range cases {
		t.Run(c.name, func(t *testing.T) {
			v := base()
			c.mutate(&v)
			d := Decide(v, idKey)
			if d.Deliver != c.deliver {
				t.Fatalf("deliver = %v", d.Deliver)
			}
			if !d.Deliver {
				return
			}
			if d.Message.Context != c.context {
				t.Fatalf("context %s", d.Message.Context)
			}
			m := d.Message
			m.T, m.Seq = contract.TypeMessage, 1
			if err := contract.ValidateMessage(m); err != nil {
				t.Fatalf("invalid: %+v", m)
			}
			if bytes.Contains([]byte(m.ExternalID+m.Chat.Key+m.Sender.Key), []byte("4915112345678")) {
				t.Fatal("a phone number crossed")
			}
			if c.check != nil {
				c.check(t, m)
			}
		})
	}
}

func TestRevoke(t *testing.T) {
	v := base()
	v.Kind, v.RevokeTargetID = "", "3EB0A1B2C3D4E5F60011"
	d := Decide(v, idKey)
	if d.Deliver || d.RevokeExternalID == "" || !d.RevokeDirect {
		t.Fatalf("%+v", d)
	}
	v.FromMe = true
	if Decide(v, idKey).RevokeExternalID != "" {
		t.Fatal("own deletions are not forwarded")
	}
}

func TestRevokeInAGroupIsMarkedNotDirect(t *testing.T) {
	v := base()
	v.ChatServer, v.Kind, v.RevokeTargetID = ServerGroup, "", "3EB0A1B2C3D4E5F60011"
	d := Decide(v, idKey)
	if d.RevokeExternalID == "" || d.RevokeDirect {
		t.Fatalf("%+v", d)
	}
}

func TestRevokeWithABadTargetIdIsDropped(t *testing.T) {
	v := base()
	v.Kind, v.RevokeTargetID = "", "3EB0-A1"
	if d := Decide(v, idKey); d.RevokeExternalID != "" || d.Deliver {
		t.Fatalf("%+v", d)
	}
}

func TestTheSameInputGivesTheSameIds(t *testing.T) {
	first, second := Decide(base(), idKey), Decide(base(), idKey)
	if first.Message.ExternalID != second.Message.ExternalID || first.Message.Chat.Key != second.Message.Chat.Key {
		t.Fatal("ids must be stable")
	}
	other := base()
	other.ChatCanonical = "999999999999999"
	if Decide(other, idKey).Message.Chat.Key == first.Message.Chat.Key {
		t.Fatal("another chat must give another key")
	}
}
