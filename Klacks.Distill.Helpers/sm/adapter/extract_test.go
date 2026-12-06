// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package adapter

import (
	"testing"
	"time"

	"github.com/google/uuid"
	"go.mau.fi/mautrix-signal/pkg/signalmeow/events"
	"go.mau.fi/mautrix-signal/pkg/signalmeow/protobuf/signalpb"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/contract"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/sm/mapper"
)

var (
	ownACI    = uuid.MustParse("11111111-1111-4111-8111-111111111111")
	otherACI  = uuid.MustParse("22222222-2222-4222-8222-222222222222")
	peerACI   = uuid.MustParse("33333333-3333-4333-8333-333333333333")
	extractAt = time.Date(2026, 12, 6, 9, 0, 0, 0, time.UTC)
)

const (
	groupChat = "Z3JvdXAtaWRlbnRpZmllcg=="
	sentMs    = uint64(1796547600000)
)

func str(s string) *string { return &s }
func u32(n uint32) *uint32 { return &n }
func u64(n uint64) *uint64 { return &n }
func flag(b bool) *bool    { return &b }
func mentionOf(id string) *signalpb.BodyRange {
	return &signalpb.BodyRange{Start: u32(0), Length: u32(1), AssociatedValue: &signalpb.BodyRange_MentionAci{MentionAci: id}}
}

func dmEvent(sender uuid.UUID, chat string, dm *signalpb.DataMessage) *events.ChatEvent {
	if dm.Timestamp == nil {
		dm.Timestamp = u64(sentMs)
	}
	return &events.ChatEvent{Info: events.MessageInfo{Sender: sender, ChatID: chat, ServerTimestamp: sentMs + 5}, Event: dm}
}

func groupV2() *signalpb.GroupContextV2 { return &signalpb.GroupContextV2{MasterKey: []byte{1, 2, 3}} }

func TestExtract(t *testing.T) {
	tests := []struct {
		name string
		ev   *events.ChatEvent
		ok   bool
		want func(v mapper.View) string
	}{
		{"direct text", dmEvent(peerACI, peerACI.String(), &signalpb.DataMessage{Body: str("hello")}), true, func(v mapper.View) string {
			switch {
			case v.SenderACI != peerACI.String(), v.GroupID != "", v.FromMe, v.SentMs != sentMs, v.Text != "hello", v.Kind != contract.KindText:
				return "direct text fields"
			case !v.Received.Equal(extractAt), v.ContactName != "", v.ProfileName != "", v.GroupLabel != "":
				return "received or names"
			case v.MentionsSelf, v.QuotesSelf, v.Disappearing, v.ViewOnce, v.DeleteTargetMs != 0:
				return "unexpected flags"
			}
			return ""
		}},
		{"group mention of self", dmEvent(peerACI, groupChat, &signalpb.DataMessage{
			Body: str("@you"), GroupV2: groupV2(), BodyRanges: []*signalpb.BodyRange{mentionOf(otherACI.String()), mentionOf(ownACI.String())},
		}), true, func(v mapper.View) string {
			if v.GroupID != groupChat || !v.MentionsSelf || v.QuotesSelf || v.Kind != contract.KindText {
				return "group mention"
			}
			return ""
		}},
		{"group mention in upper case", dmEvent(peerACI, groupChat, &signalpb.DataMessage{
			Body: str("@you"), GroupV2: groupV2(), BodyRanges: []*signalpb.BodyRange{mentionOf("11111111-1111-4111-8111-111111111111")},
		}), true, func(v mapper.View) string {
			if !v.MentionsSelf {
				return "mention"
			}
			return ""
		}},
		{"group mention by binary aci", dmEvent(peerACI, groupChat, &signalpb.DataMessage{
			Body: str("@you"), GroupV2: groupV2(), BodyRanges: []*signalpb.BodyRange{
				{Start: u32(0), Length: u32(1), AssociatedValue: &signalpb.BodyRange_MentionAciBinary{MentionAciBinary: ownACI[:]}},
			},
		}), true, func(v mapper.View) string {
			if !v.MentionsSelf {
				return "binary mention"
			}
			return ""
		}},
		{"group mention of another account", dmEvent(peerACI, groupChat, &signalpb.DataMessage{
			Body: str("@other"), GroupV2: groupV2(), BodyRanges: []*signalpb.BodyRange{mentionOf(otherACI.String())},
		}), true, func(v mapper.View) string {
			if v.MentionsSelf || v.GroupID != groupChat {
				return "mention of another account"
			}
			return ""
		}},
		{"quote of self", dmEvent(peerACI, groupChat, &signalpb.DataMessage{
			Body: str("yes"), GroupV2: groupV2(), Quote: &signalpb.DataMessage_Quote{Id: u64(5), AuthorAci: str(ownACI.String())},
		}), true, func(v mapper.View) string {
			if !v.QuotesSelf || v.MentionsSelf {
				return "quote of self"
			}
			return ""
		}},
		{"quote of self by binary aci", dmEvent(peerACI, groupChat, &signalpb.DataMessage{
			Body: str("yes"), GroupV2: groupV2(), Quote: &signalpb.DataMessage_Quote{Id: u64(5), AuthorAciBinary: ownACI[:]},
		}), true, func(v mapper.View) string {
			if !v.QuotesSelf {
				return "binary quote"
			}
			return ""
		}},
		{"edit synced from the own other device", &events.ChatEvent{
			Info: events.MessageInfo{Sender: ownACI, ChatID: peerACI.String()},
			Event: &signalpb.EditMessage{
				TargetSentTimestamp: u64(sentMs),
				DataMessage:         &signalpb.DataMessage{Body: str("corrected"), Timestamp: u64(sentMs + 1)},
			},
		}, true, func(v mapper.View) string {
			if !v.FromMe || v.Kind != "" {
				return "own edit"
			}
			return ""
		}},
		{"quote of another account", dmEvent(peerACI, groupChat, &signalpb.DataMessage{
			Body: str("yes"), GroupV2: groupV2(), Quote: &signalpb.DataMessage_Quote{Id: u64(5), AuthorAci: str(otherACI.String())},
		}), true, func(v mapper.View) string {
			if v.QuotesSelf {
				return "quote of another account"
			}
			return ""
		}},
		{"photo without text", dmEvent(peerACI, peerACI.String(), &signalpb.DataMessage{
			Attachments: []*signalpb.AttachmentPointer{{ContentType: str("image/jpeg")}},
		}), true, func(v mapper.View) string {
			if v.Kind != contract.KindPhoto || v.Text != "" {
				return "photo"
			}
			return ""
		}},
		{"video with caption", dmEvent(peerACI, peerACI.String(), &signalpb.DataMessage{
			Body: str("look"), Attachments: []*signalpb.AttachmentPointer{{ContentType: str("video/mp4")}},
		}), true, func(v mapper.View) string {
			if v.Kind != contract.KindVideo || v.Text != "look" {
				return "video"
			}
			return ""
		}},
		{"voice note", dmEvent(peerACI, peerACI.String(), &signalpb.DataMessage{
			Attachments: []*signalpb.AttachmentPointer{{ContentType: str("audio/aac"), Flags: u32(uint32(signalpb.AttachmentPointer_VOICE_MESSAGE))}},
		}), true, func(v mapper.View) string {
			if v.Kind != contract.KindVoice {
				return "voice"
			}
			return ""
		}},
		{"long text only", dmEvent(peerACI, peerACI.String(), &signalpb.DataMessage{
			Body: str("truncated start"), Attachments: []*signalpb.AttachmentPointer{{ContentType: str("text/x-signal-plain")}},
		}), true, func(v mapper.View) string {
			if v.Kind != contract.KindText || v.Text != "truncated start" {
				return "long text"
			}
			return ""
		}},
		{"long text and photo", dmEvent(peerACI, peerACI.String(), &signalpb.DataMessage{
			Body: str("truncated start"), Attachments: []*signalpb.AttachmentPointer{
				{ContentType: str("text/x-signal-plain")}, {ContentType: str("image/png")},
			},
		}), true, func(v mapper.View) string {
			if v.Kind != contract.KindPhoto {
				return "long text and photo"
			}
			return ""
		}},
		{"two attachments take the first media one", dmEvent(peerACI, peerACI.String(), &signalpb.DataMessage{
			Attachments: []*signalpb.AttachmentPointer{{ContentType: str("application/pdf")}, {ContentType: str("image/png")}},
		}), true, func(v mapper.View) string {
			if v.Kind != contract.KindFile {
				return "two attachments"
			}
			return ""
		}},
		{"long text without body", dmEvent(peerACI, peerACI.String(), &signalpb.DataMessage{
			Attachments: []*signalpb.AttachmentPointer{{ContentType: str("text/x-signal-plain")}},
		}), true, func(v mapper.View) string {
			if v.Kind != "" {
				return "long text without body"
			}
			return ""
		}},
		{"audio file", dmEvent(peerACI, peerACI.String(), &signalpb.DataMessage{
			Attachments: []*signalpb.AttachmentPointer{{ContentType: str("audio/mpeg")}},
		}), true, func(v mapper.View) string {
			if v.Kind != contract.KindFile {
				return "audio file"
			}
			return ""
		}},
		{"document", dmEvent(peerACI, peerACI.String(), &signalpb.DataMessage{
			Attachments: []*signalpb.AttachmentPointer{{ContentType: str("application/pdf")}},
		}), true, func(v mapper.View) string {
			if v.Kind != contract.KindFile {
				return "document"
			}
			return ""
		}},
		{"sticker", dmEvent(peerACI, peerACI.String(), &signalpb.DataMessage{Sticker: &signalpb.DataMessage_Sticker{}}), true, func(v mapper.View) string {
			if v.Kind != contract.KindSticker {
				return "sticker"
			}
			return ""
		}},
		{"reaction", dmEvent(peerACI, peerACI.String(), &signalpb.DataMessage{
			Reaction: &signalpb.DataMessage_Reaction{Emoji: str("+"), TargetAuthorAci: str(ownACI.String()), TargetSentTimestamp: u64(7)},
		}), true, func(v mapper.View) string {
			if v.Kind != "" || v.DeleteTargetMs != 0 {
				return "reaction"
			}
			return ""
		}},
		{"remote delete", dmEvent(peerACI, peerACI.String(), &signalpb.DataMessage{
			Delete: &signalpb.DataMessage_Delete{TargetSentTimestamp: u64(sentMs - 1000)},
		}), true, func(v mapper.View) string {
			if v.DeleteTargetMs != sentMs-1000 || v.Kind != "" {
				return "delete"
			}
			return ""
		}},
		{"disappearing", dmEvent(peerACI, peerACI.String(), &signalpb.DataMessage{Body: str("x"), ExpireTimer: u32(3600)}), true, func(v mapper.View) string {
			if !v.Disappearing || v.ViewOnce || v.Kind != contract.KindText {
				return "disappearing"
			}
			return ""
		}},
		{"timer set to zero", dmEvent(peerACI, peerACI.String(), &signalpb.DataMessage{Body: str("x"), ExpireTimer: u32(0)}), true, func(v mapper.View) string {
			if v.Disappearing {
				return "timer zero"
			}
			return ""
		}},
		{"view once", dmEvent(peerACI, peerACI.String(), &signalpb.DataMessage{
			IsViewOnce: flag(true), Attachments: []*signalpb.AttachmentPointer{{ContentType: str("image/jpeg")}},
		}), true, func(v mapper.View) string {
			if !v.ViewOnce || v.Disappearing {
				return "view once"
			}
			return ""
		}},
		{"timer update without content", dmEvent(peerACI, peerACI.String(), &signalpb.DataMessage{
			Flags: u32(uint32(signalpb.DataMessage_EXPIRATION_TIMER_UPDATE)), ExpireTimer: u32(60),
		}), true, func(v mapper.View) string {
			if v.Kind != "" {
				return "timer update"
			}
			return ""
		}},
		{"sync transcript of own message", dmEvent(ownACI, peerACI.String(), &signalpb.DataMessage{Body: str("sent from my phone")}), true, func(v mapper.View) string {
			if !v.FromMe || v.SenderACI != ownACI.String() {
				return "from me"
			}
			return ""
		}},
		{"edit", &events.ChatEvent{
			Info: events.MessageInfo{Sender: peerACI, ChatID: peerACI.String()},
			Event: &signalpb.EditMessage{
				TargetSentTimestamp: u64(sentMs),
				DataMessage:         &signalpb.DataMessage{Body: str("corrected"), Timestamp: u64(sentMs + 60000)},
			},
		}, true, func(v mapper.View) string {
			if v.Kind != "" || v.SentMs != sentMs+60000 || v.Text != "corrected" || v.SenderACI != peerACI.String() {
				return "edit"
			}
			return ""
		}},
		{"edit of a group mention keeps the group", &events.ChatEvent{
			Info: events.MessageInfo{Sender: peerACI, ChatID: groupChat},
			Event: &signalpb.EditMessage{
				TargetSentTimestamp: u64(sentMs),
				DataMessage: &signalpb.DataMessage{
					Body: str("@you"), Timestamp: u64(sentMs + 1), GroupV2: groupV2(), BodyRanges: []*signalpb.BodyRange{mentionOf(ownACI.String())},
				},
			},
		}, true, func(v mapper.View) string {
			if v.Kind != "" || v.GroupID != groupChat || !v.MentionsSelf {
				return "edit in group"
			}
			return ""
		}},
		{"typing", &events.ChatEvent{Info: events.MessageInfo{Sender: peerACI, ChatID: peerACI.String()}, Event: &signalpb.TypingMessage{}}, false, nil},
		{"edit without data message", &events.ChatEvent{Info: events.MessageInfo{Sender: peerACI}, Event: &signalpb.EditMessage{}}, false, nil},
		{"nil content", &events.ChatEvent{Info: events.MessageInfo{Sender: peerACI}}, false, nil},
		{"nil event", nil, false, nil},
	}
	for _, tc := range tests {
		t.Run(tc.name, func(t *testing.T) {
			v, ok := extract(tc.ev, ownACI, extractAt)
			if ok != tc.ok {
				t.Fatalf("ok %v, want %v (view %+v)", ok, tc.ok, v)
			}
			if tc.want == nil {
				return
			}
			if problem := tc.want(v); problem != "" {
				t.Fatalf("%s: view %+v", problem, v)
			}
		})
	}
}

func TestAGroupMessageAlwaysCarriesItsGroupID(t *testing.T) {
	for name, dm := range map[string]*signalpb.DataMessage{
		"plain text":  {Body: str("chatter"), GroupV2: groupV2()},
		"reaction":    {GroupV2: groupV2(), Reaction: &signalpb.DataMessage_Reaction{Emoji: str("+")}},
		"photo":       {GroupV2: groupV2(), Attachments: []*signalpb.AttachmentPointer{{ContentType: str("image/png")}}},
		"remote drop": {GroupV2: groupV2(), Delete: &signalpb.DataMessage_Delete{TargetSentTimestamp: u64(9)}},
	} {
		v, ok := extract(dmEvent(peerACI, groupChat, dm), ownACI, extractAt)
		if !ok || v.GroupID != groupChat {
			t.Fatalf("%s: group id %q, ok %v", name, v.GroupID, ok)
		}
	}
	if _, ok := extract(dmEvent(peerACI, "", &signalpb.DataMessage{Body: str("x"), GroupV2: groupV2()}), ownACI, extractAt); ok {
		t.Fatal("a group message without a chat identifier must be dropped, not read as a direct message")
	}
	if v, _ := extract(dmEvent(peerACI, peerACI.String(), &signalpb.DataMessage{Body: str("x")}), ownACI, extractAt); v.GroupID != "" {
		t.Fatalf("a direct message got group id %q", v.GroupID)
	}
}

func TestAnUnknownOwnAccountNeverMatches(t *testing.T) {
	ev := dmEvent(peerACI, groupChat, &signalpb.DataMessage{
		Body: str("x"), GroupV2: groupV2(), BodyRanges: []*signalpb.BodyRange{mentionOf(uuid.Nil.String())},
		Quote: &signalpb.DataMessage_Quote{AuthorAci: str(uuid.Nil.String())},
	})
	v, _ := extract(ev, uuid.Nil, extractAt)
	if v.MentionsSelf || v.QuotesSelf || v.FromMe {
		t.Fatalf("matched against a nil own account: %+v", v)
	}
}

func TestExtractedViewsThroughTheRules(t *testing.T) {
	idKey := []byte("0123456789abcdef0123456789abcdef")
	deliver := func(ev *events.ChatEvent) (contract.Message, bool) {
		v, ok := extract(ev, ownACI, extractAt)
		if !ok {
			return contract.Message{}, false
		}
		return mapper.Decide(v, idKey, extractAt)
	}
	if m, ok := deliver(dmEvent(peerACI, peerACI.String(), &signalpb.DataMessage{Body: str("hi")})); !ok || m.Context != contract.ContextDirect {
		t.Fatalf("direct message: %+v %v", m, ok)
	}
	if _, ok := deliver(dmEvent(peerACI, groupChat, &signalpb.DataMessage{Body: str("chatter"), GroupV2: groupV2()})); ok {
		t.Fatal("group chatter was delivered")
	}
	if m, ok := deliver(dmEvent(peerACI, groupChat, &signalpb.DataMessage{
		Body: str("@you"), GroupV2: groupV2(), BodyRanges: []*signalpb.BodyRange{mentionOf(ownACI.String())},
	})); !ok || m.Context != contract.ContextMention {
		t.Fatalf("group mention: %+v %v", m, ok)
	}
	if _, ok := deliver(dmEvent(ownACI, peerACI.String(), &signalpb.DataMessage{Body: str("mine")})); ok {
		t.Fatal("an own message was delivered")
	}
	edit := &events.ChatEvent{
		Info:  events.MessageInfo{Sender: peerACI, ChatID: peerACI.String()},
		Event: &signalpb.EditMessage{TargetSentTimestamp: u64(sentMs), DataMessage: &signalpb.DataMessage{Body: str("again"), Timestamp: u64(sentMs + 1)}},
	}
	if _, ok := deliver(edit); ok {
		t.Fatal("an edit was delivered as a second note")
	}
	v, _ := extract(dmEvent(peerACI, peerACI.String(), &signalpb.DataMessage{Delete: &signalpb.DataMessage_Delete{TargetSentTimestamp: u64(sentMs)}}), ownACI, extractAt)
	if r, ok := mapper.Revoke(v, idKey); !ok || !r.Direct {
		t.Fatalf("revoke: %+v %v", r, ok)
	}
}
