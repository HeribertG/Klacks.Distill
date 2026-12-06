// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package mapper

import (
	"bytes"
	"encoding/base64"
	"encoding/json"
	"testing"
	"time"

	fixtures "github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/contract"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/contract"
)

var (
	idKey = bytes.Repeat([]byte{1}, 32)
	now   = time.Date(2026, 11, 28, 9, 0, 0, 0, time.UTC)
)

const (
	aci     = "c0ffee00-1111-4222-8333-444455556666"
	groupID = "AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8="
	sentMs  = 1795853100123
)

func base() View {
	return View{
		SenderACI: aci, SentMs: sentMs, Received: time.Date(2026, 11, 28, 8, 5, 1, 0, time.UTC),
		Text: "Kommst du morgen?", Kind: contract.KindText, ContactName: "Anna",
	}
}

func inGroup(v *View) { v.GroupID = groupID; v.GroupLabel = "Verein" }

func TestDecide(t *testing.T) {
	cases := []struct {
		name    string
		mutate  func(*View)
		deliver bool
		context string
		check   func(t *testing.T, m contract.Message)
	}{
		{"direct", func(v *View) {}, true, contract.ContextDirect, func(t *testing.T, m contract.Message) {
			if m.PreviewSource != "Kommst du morgen?" || m.Sender.Name != "Anna" || m.Sender.NameSource != "contact" || m.Chat.Label != "Anna" ||
				m.Chat.Kind != "direct" || m.Chat.Key != m.Sender.Key || m.ContentKind != "text" || m.Sender.IsBot || m.Flags.FromMe {
				t.Fatalf("%+v", m)
			}
			if m.SentUTC != "2026-11-28T08:05:00Z" || m.ServerUTC != "2026-11-28T08:05:01Z" {
				t.Fatalf("%s %s", m.SentUTC, m.ServerUTC)
			}
		}},
		{"stranger is a direct message", func(v *View) { v.MessageRequest = true }, true, contract.ContextDirect, nil},
		{"no sent time", func(v *View) { v.SentMs = 0 }, false, "", nil},
		{"sent time beyond the utc pattern", func(v *View) { v.SentMs = maxMs + 1 }, false, "", nil},
		{"no sender", func(v *View) { v.SenderACI = "" }, false, "", nil},
		{"from me", func(v *View) { v.FromMe = true }, false, "", nil},
		{"reaction, edit or typing", func(v *View) { v.Kind = "" }, false, "", nil},
		{"a deletion is no note", func(v *View) { v.DeleteTargetMs = sentMs - 1 }, false, "", nil},
		{"group chatter", inGroup, false, "", nil},
		{"group mention", func(v *View) { inGroup(v); v.MentionsSelf = true }, true, contract.ContextMention, func(t *testing.T, m contract.Message) {
			if m.Chat.Kind != "group" || m.Chat.Label != "Verein" || m.Chat.Key == m.Sender.Key {
				t.Fatalf("%+v", m)
			}
		}},
		{"group quote of me", func(v *View) { inGroup(v); v.QuotesSelf = true }, true, contract.ContextReply, nil},
		{"mention wins over reply", func(v *View) { inGroup(v); v.QuotesSelf = true; v.MentionsSelf = true }, true, contract.ContextMention, nil},
		{"a quote in a direct chat is a direct message", func(v *View) { v.QuotesSelf = true; v.MentionsSelf = true }, true, contract.ContextDirect, nil},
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
		{"photo keeps its kind", func(v *View) { v.Kind = contract.KindPhoto }, true, contract.ContextDirect, func(t *testing.T, m contract.Message) {
			if m.ContentKind != "photo" {
				t.Fatalf("%+v", m)
			}
		}},
		{"profile name fallback", func(v *View) { v.ContactName = ""; v.ProfileName = "Anni" }, true, contract.ContextDirect, func(t *testing.T, m contract.Message) {
			if m.Sender.Name != "Anni" || m.Sender.NameSource != "profile" || m.Chat.Label != "Anni" {
				t.Fatalf("%+v", m)
			}
		}},
		{"contact name wins over profile name", func(v *View) { v.ProfileName = "Anni" }, true, contract.ContextDirect, func(t *testing.T, m contract.Message) {
			if m.Sender.Name != "Anna" || m.Sender.NameSource != "contact" {
				t.Fatalf("%+v", m)
			}
		}},
		{"a phone-number contact name falls through to the profile name", func(v *View) { v.ContactName = "+41 79 123 45 67"; v.ProfileName = "Anni" }, true, contract.ContextDirect, func(t *testing.T, m contract.Message) {
			if m.Sender.Name != "Anni" || m.Sender.NameSource != "profile" {
				t.Fatalf("%+v", m)
			}
		}},
		{"phone number as name is dropped", func(v *View) { v.ContactName = ""; v.ProfileName = "+49 151 12345678" }, true, contract.ContextDirect, func(t *testing.T, m contract.Message) {
			if m.Sender.Name != "" || m.Sender.NameSource != "none" || m.Chat.Label != "" {
				t.Fatalf("%+v", m)
			}
		}},
		{"no names at all", func(v *View) { v.ContactName = "" }, true, contract.ContextDirect, func(t *testing.T, m contract.Message) {
			if m.Sender.Name != "" || m.Sender.NameSource != "none" {
				t.Fatalf("%+v", m)
			}
		}},
		{"a group without a known label has an empty label", func(v *View) { inGroup(v); v.MentionsSelf = true; v.GroupLabel = "" }, true, contract.ContextMention, func(t *testing.T, m contract.Message) {
			if m.Chat.Label != "" {
				t.Fatalf("%+v", m)
			}
		}},
		{"long text is cut to the preview limit", func(v *View) {
			v.Text = string(bytes.Repeat([]byte("ä"), contract.MaxPreviewRunes+50))
		}, true, contract.ContextDirect, func(t *testing.T, m contract.Message) {
			if got := len([]rune(m.PreviewSource)); got != contract.MaxPreviewRunes {
				t.Fatalf("preview has %d code points", got)
			}
		}},
		{"long names and labels are cut", func(v *View) {
			inGroup(v)
			v.MentionsSelf = true
			v.ContactName = string(bytes.Repeat([]byte("ä"), contract.MaxLabelRunes+9))
			v.GroupLabel = string(bytes.Repeat([]byte("ö"), contract.MaxLabelRunes+9))
		}, true, contract.ContextMention, func(t *testing.T, m contract.Message) {
			if len([]rune(m.Sender.Name)) != contract.MaxLabelRunes || len([]rune(m.Chat.Label)) != contract.MaxLabelRunes {
				t.Fatalf("%d %d", len([]rune(m.Sender.Name)), len([]rune(m.Chat.Label)))
			}
		}},
	}
	for _, c := range cases {
		t.Run(c.name, func(t *testing.T) {
			v := base()
			c.mutate(&v)
			m, ok := Decide(v, idKey, now)
			if ok != c.deliver {
				t.Fatalf("deliver = %v", ok)
			}
			if !ok {
				return
			}
			if m.Context != c.context {
				t.Fatalf("context %s", m.Context)
			}
			m.T, m.Seq = contract.TypeMessage, 1
			if err := contract.ValidateMessage(m); err != nil {
				t.Fatalf("invalid: %+v", m)
			}
			if wantID := m.Sender.Key + ":1795853100123"; m.ExternalID != wantID {
				t.Fatalf("external id %s, want %s", m.ExternalID, wantID)
			}
			if bytes.Contains([]byte(m.ExternalID+m.Chat.Key+m.Sender.Key), []byte(aci)) {
				t.Fatal("an account id crossed")
			}
			if c.check != nil {
				c.check(t, m)
			}
		})
	}
}

func TestNowStandsInForAMissingReceivedTime(t *testing.T) {
	v := base()
	v.Received = time.Time{}
	m, ok := Decide(v, idKey, now)
	if !ok || m.ServerUTC != "2026-11-28T09:00:00Z" {
		t.Fatalf("%v %+v", ok, m)
	}
}

func TestRevoke(t *testing.T) {
	v := base()
	v.Kind, v.DeleteTargetMs = "", 1795853100001
	r, ok := Revoke(v, idKey)
	id := r.ExternalID
	if !ok || !r.Direct || !contract.ValidExternalID(id) {
		t.Fatalf("%+v %v", r, ok)
	}
	original := base()
	original.SentMs = v.DeleteTargetMs
	m, delivered := Decide(original, idKey, now)
	if !delivered || m.ExternalID != id {
		t.Fatalf("the revoke must name the delivered note: %q vs %q", id, m.ExternalID)
	}
	if _, ok := Decide(v, idKey, now); ok {
		t.Fatal("a deletion is no note")
	}
}

func TestRevokeFlagsWhetherTheChatIsDirect(t *testing.T) {
	v := base()
	inGroup(&v)
	v.Kind, v.DeleteTargetMs = "", 1795853100001
	direct := base()
	direct.DeleteTargetMs = v.DeleteTargetMs
	groupChat, ok := Revoke(v, idKey)
	directChat, _ := Revoke(direct, idKey)
	if !ok || groupChat.Direct || !directChat.Direct {
		t.Fatalf("direct flags: group %v, direct %v", groupChat.Direct, directChat.Direct)
	}
	if groupChat.ExternalID != directChat.ExternalID {
		t.Fatalf("the id is keyed by sender and time only: %q %q", groupChat.ExternalID, directChat.ExternalID)
	}
}

func TestRevokeIsDroppedWhenItCannotName(t *testing.T) {
	for name, mutate := range map[string]func(*View){
		"from me":        func(v *View) { v.FromMe = true },
		"no target":      func(v *View) { v.DeleteTargetMs = 0 },
		"target too big": func(v *View) { v.DeleteTargetMs = maxMs + 1 },
		"no sender":      func(v *View) { v.SenderACI = "" },
	} {
		t.Run(name, func(t *testing.T) {
			v := base()
			v.DeleteTargetMs = 1795853100001
			mutate(&v)
			if r, ok := Revoke(v, idKey); ok || r != (Revocation{}) {
				t.Fatalf("%+v %v", r, ok)
			}
		})
	}
}

func TestTheSameInputGivesTheSameIds(t *testing.T) {
	first, _ := Decide(base(), idKey, now)
	second, _ := Decide(base(), idKey, now)
	if first.ExternalID != second.ExternalID || first.Chat.Key != second.Chat.Key {
		t.Fatal("ids must be stable")
	}
	other := base()
	other.SenderACI = "c0ffee00-1111-4222-8333-444455556667"
	if m, _ := Decide(other, idKey, now); m.Chat.Key == first.Chat.Key || m.Sender.Key == first.Sender.Key {
		t.Fatal("another sender must give another key")
	}
}

func TestTheDistillVectorsOfTheSignalRows(t *testing.T) {
	raw, err := fixtures.Files.ReadFile("helper-contract/id-key-vectors.json")
	if err != nil {
		t.Fatal(err)
	}
	var file struct {
		IDKey   string                                       `json:"idKey"`
		Vectors []struct{ Network, CanonicalID, Key string } `json:"vectors"`
	}
	if err := json.Unmarshal(raw, &file); err != nil {
		t.Fatal(err)
	}
	vectorKey, err := base64.StdEncoding.DecodeString(file.IDKey)
	if err != nil {
		t.Fatal(err)
	}
	var signal []struct{ Network, CanonicalID, Key string }
	for _, v := range file.Vectors {
		if v.Network == Network {
			signal = append(signal, v)
		}
	}
	if len(signal) != 2 {
		t.Fatalf("expected 2 signal vectors, got %d", len(signal))
	}
	account, group := signal[0], signal[1]

	direct := base()
	direct.SenderACI = account.CanonicalID
	m, ok := Decide(direct, vectorKey, now)
	if !ok || m.Sender.Key != account.Key || m.Chat.Key != account.Key {
		t.Fatalf("%v %+v", ok, m)
	}

	inGroup(&direct)
	direct.GroupID, direct.MentionsSelf = group.CanonicalID, true
	m, ok = Decide(direct, vectorKey, now)
	if !ok || m.Sender.Key != account.Key || m.Chat.Key != group.Key {
		t.Fatalf("%v %+v", ok, m)
	}
}
