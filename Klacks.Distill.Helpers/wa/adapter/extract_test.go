// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package adapter

import (
	"testing"
	"time"

	"go.mau.fi/whatsmeow/proto/waCommon"
	"go.mau.fi/whatsmeow/proto/waE2E"
	"go.mau.fi/whatsmeow/types"
	"go.mau.fi/whatsmeow/types/events"
	"google.golang.org/protobuf/proto"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/contract"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/wa/mapper"
)

var me = Self{PN: types.NewJID("41790000042", types.DefaultUserServer), LID: types.NewJID("111111111111111", types.HiddenUserServer)}

func identityCanon(j types.JID) string { return j.User }

type viewCheck struct{ mapper.View }

func (v viewCheck) expect(t *testing.T, ok bool, what string) {
	t.Helper()
	if !ok {
		t.Fatalf("%s: view %+v", what, v.View)
	}
}

func (v viewCheck) expectText(t *testing.T, want string) {
	t.Helper()
	if v.Text != want {
		t.Fatalf("text %q, want %q", v.Text, want)
	}
}

func groupMsg(m *waE2E.Message) *events.Message {
	return &events.Message{
		Info: types.MessageInfo{
			MessageSource: types.MessageSource{Chat: types.NewJID("120363000000000001", types.GroupServer), Sender: types.NewJID("4915112345678", types.DefaultUserServer), IsGroup: true},
			ID:            "3EB0A1B2C3D4E5F60002", Timestamp: time.Date(2026, 11, 28, 8, 6, 0, 0, time.UTC), PushName: "Anna",
		},
		Message: m,
	}
}

func extended(text string, ctx *waE2E.ContextInfo) *waE2E.Message {
	return &waE2E.Message{ExtendedTextMessage: &waE2E.ExtendedTextMessage{Text: proto.String(text), ContextInfo: ctx}}
}

func TestExtract(t *testing.T) {
	mention := groupMsg(extended("@Owner kommst du?", &waE2E.ContextInfo{MentionedJID: []string{"111111111111111@lid"}}))
	mentionByPN := groupMsg(extended("@Owner", &waE2E.ContextInfo{MentionedJID: []string{"41790000042:7@s.whatsapp.net"}}))
	mentionOfSomeoneElse := groupMsg(extended("@Peter", &waE2E.ContextInfo{MentionedJID: []string{"222222222222222@lid"}}))
	reply := groupMsg(extended("ja", &waE2E.ContextInfo{Participant: proto.String("41790000042@s.whatsapp.net"), StanzaID: proto.String("ABC")}))
	replyToSomeoneElse := groupMsg(extended("ja", &waE2E.ContextInfo{Participant: proto.String("222222222222222@lid"), StanzaID: proto.String("ABC")}))
	everyone := groupMsg(extended("@alle", &waE2E.ContextInfo{GroupMentions: []*waE2E.GroupMention{{GroupJID: proto.String("120363000000000001@g.us")}}}))
	everyone.IsGroupMentioned = true
	photo := groupMsg(&waE2E.Message{ImageMessage: &waE2E.ImageMessage{Caption: proto.String("Bild"), ViewOnce: proto.Bool(true)}})
	unwrappedViewOnce := groupMsg(&waE2E.Message{ImageMessage: &waE2E.ImageMessage{Caption: proto.String("Bild")}})
	unwrappedViewOnce.IsViewOnceV2 = true
	ephemeral := groupMsg(extended("weg", &waE2E.ContextInfo{Expiration: proto.Uint32(86400)}))
	ephemeralWrapper := groupMsg(extended("weg", nil))
	ephemeralWrapper.IsEphemeral = true
	revoke := groupMsg(&waE2E.Message{ProtocolMessage: &waE2E.ProtocolMessage{Type: waE2E.ProtocolMessage_REVOKE.Enum(),
		Key: &waCommon.MessageKey{ID: proto.String("3EB0A1B2C3D4E5F60011")}}})
	protocolOther := groupMsg(&waE2E.Message{ProtocolMessage: &waE2E.ProtocolMessage{Type: waE2E.ProtocolMessage_EPHEMERAL_SETTING.Enum()}})
	reaction := groupMsg(&waE2E.Message{ReactionMessage: &waE2E.ReactionMessage{Text: proto.String("👍")}})
	voice := groupMsg(&waE2E.Message{AudioMessage: &waE2E.AudioMessage{PTT: proto.Bool(true)}})
	audioFile := groupMsg(&waE2E.Message{AudioMessage: &waE2E.AudioMessage{}})
	limited := groupMsg(&waE2E.Message{Conversation: proto.String("x"),
		MessageContextInfo: &waE2E.MessageContextInfo{LimitSharingV2: &waCommon.LimitSharing{SharingLimited: proto.Bool(true)}}})
	limitedV1 := groupMsg(&waE2E.Message{Conversation: proto.String("x"),
		MessageContextInfo: &waE2E.MessageContextInfo{LimitSharing: &waCommon.LimitSharing{SharingLimited: proto.Bool(true)}}})
	plain := groupMsg(&waE2E.Message{Conversation: proto.String("hallo")})
	edit := groupMsg(extended("korrigiert", nil))
	edit.IsEdit = true
	poll := groupMsg(&waE2E.Message{PollCreationMessageV3: &waE2E.PollCreationMessage{Name: proto.String("Wann?")}})
	pollReply := groupMsg(&waE2E.Message{PollCreationMessageV3: &waE2E.PollCreationMessage{Name: proto.String("Wann?"),
		ContextInfo: &waE2E.ContextInfo{Participant: proto.String("111111111111111@lid")}}})
	location := groupMsg(&waE2E.Message{LocationMessage: &waE2E.LocationMessage{ContextInfo: &waE2E.ContextInfo{MentionedJID: []string{"111111111111111@lid"}}}})
	bot := groupMsg(extended("hi", nil))
	bot.Info.Sender = types.NewJID("867051314767696", types.BotServer)

	cases := []struct {
		name  string
		evt   *events.Message
		check func(t *testing.T, v viewCheck)
	}{
		{"mention by lid", mention, func(t *testing.T, v viewCheck) {
			v.expect(t, v.MentionsSelf, "mention")
			v.expectText(t, "@Owner kommst du?")
		}},
		{"mention by phone number with a device suffix", mentionByPN, func(t *testing.T, v viewCheck) { v.expect(t, v.MentionsSelf, "mention") }},
		{"mention of someone else", mentionOfSomeoneElse, func(t *testing.T, v viewCheck) { v.expect(t, !v.MentionsSelf && !v.RepliesToSelf, "no mention") }},
		{"reply to own pn", reply, func(t *testing.T, v viewCheck) { v.expect(t, v.RepliesToSelf && !v.MentionsSelf, "reply") }},
		{"reply to someone else", replyToSomeoneElse, func(t *testing.T, v viewCheck) { v.expect(t, !v.RepliesToSelf, "no reply") }},
		{"group-wide mention", everyone, func(t *testing.T, v viewCheck) {
			v.expect(t, v.GroupMentioned && !v.MentionsSelf, "group-wide mention")
		}},
		{"view once photo", photo, func(t *testing.T, v viewCheck) {
			v.expect(t, v.ViewOnce && v.Kind == contract.KindPhoto, "view once photo")
		}},
		{"view once by wrapper", unwrappedViewOnce, func(t *testing.T, v viewCheck) { v.expect(t, v.ViewOnce, "view once wrapper") }},
		{"expiration", ephemeral, func(t *testing.T, v viewCheck) { v.expect(t, v.Disappearing, "disappearing") }},
		{"ephemeral wrapper", ephemeralWrapper, func(t *testing.T, v viewCheck) { v.expect(t, v.Disappearing, "disappearing") }},
		{"revoke", revoke, func(t *testing.T, v viewCheck) {
			v.expect(t, v.RevokeTargetID == "3EB0A1B2C3D4E5F60011" && v.Kind == "", "revoke")
		}},
		{"other protocol message", protocolOther, func(t *testing.T, v viewCheck) { v.expect(t, v.Kind == "" && v.RevokeTargetID == "", "no note") }},
		{"reaction", reaction, func(t *testing.T, v viewCheck) { v.expect(t, v.Kind == "", "reaction is no note") }},
		{"voice", voice, func(t *testing.T, v viewCheck) { v.expect(t, v.Kind == contract.KindVoice, "voice") }},
		{"audio file", audioFile, func(t *testing.T, v viewCheck) { v.expect(t, v.Kind == contract.KindFile, "file") }},
		{"limit sharing v2", limited, func(t *testing.T, v viewCheck) { v.expect(t, v.Restricted, "restricted") }},
		{"limit sharing v1", limitedV1, func(t *testing.T, v viewCheck) { v.expect(t, v.Restricted, "restricted") }},
		{"plain is not restricted", plain, func(t *testing.T, v viewCheck) { v.expect(t, !v.Restricted && !v.ViewOnce && !v.Disappearing, "plain") }},
		{"edit is no note", edit, func(t *testing.T, v viewCheck) { v.expect(t, v.Kind == "", "edit") }},
		{"poll has a kind and no text", poll, func(t *testing.T, v viewCheck) { v.expect(t, v.Kind == contract.KindPoll && v.Text == "", "poll") }},
		{"reply to own message carried by a poll", pollReply, func(t *testing.T, v viewCheck) { v.expect(t, v.RepliesToSelf, "reply") }},
		{"mention carried by a location", location, func(t *testing.T, v viewCheck) {
			v.expect(t, v.Kind == contract.KindLocation && v.MentionsSelf, "mention")
		}},
		{"bot sender", bot, func(t *testing.T, v viewCheck) { v.expect(t, v.SenderIsBot, "bot") }},
	}
	for _, c := range cases {
		t.Run(c.name, func(t *testing.T) {
			c.check(t, viewCheck{Extract(c.evt, me, identityCanon)})
		})
	}
}

func TestExtractCopiesTheEnvelope(t *testing.T) {
	e := groupMsg(extended("hallo", nil))
	v := Extract(e, me, identityCanon)
	if v.ChatServer != types.GroupServer || v.ChatCanonical != "120363000000000001" || v.SenderCanonical != "4915112345678" ||
		v.MessageID != "3EB0A1B2C3D4E5F60002" || v.PushName != "Anna" || !v.Sent.Equal(e.Info.Timestamp) || v.FromMe {
		t.Fatalf("%+v", v)
	}
	e.Info.IsFromMe = true
	if !Extract(e, me, identityCanon).FromMe {
		t.Fatal("fromMe must reach the mapper")
	}
}

func TestExtractedViewsThroughTheRules(t *testing.T) {
	key := make([]byte, 32)
	everyone := groupMsg(extended("@alle", &waE2E.ContextInfo{GroupMentions: []*waE2E.GroupMention{{GroupJID: proto.String("120363000000000001@g.us")}}}))
	everyone.IsGroupMentioned = true
	if mapper.Decide(Extract(everyone, me, identityCanon), key).Deliver {
		t.Fatal("a group-wide mention must not be delivered")
	}
	chatter := groupMsg(extended("hallo zusammen", nil))
	if mapper.Decide(Extract(chatter, me, identityCanon), key).Deliver {
		t.Fatal("group chatter must not be delivered")
	}
	personal := groupMsg(extended("@Owner", &waE2E.ContextInfo{MentionedJID: []string{"111111111111111@lid"}}))
	if d := mapper.Decide(Extract(personal, me, identityCanon), key); !d.Deliver || d.Message.Context != contract.ContextMention {
		t.Fatalf("%+v", d)
	}
	deletion := groupMsg(&waE2E.Message{ProtocolMessage: &waE2E.ProtocolMessage{Type: waE2E.ProtocolMessage_REVOKE.Enum(),
		Key: &waCommon.MessageKey{ID: proto.String("3EB0A1B2C3D4E5F60011")}}})
	if d := mapper.Decide(Extract(deletion, me, identityCanon), key); d.Deliver || d.RevokeExternalID == "" || d.RevokeDirect {
		t.Fatalf("%+v", d)
	}
}

func TestSelfRecognisesBothAddressesAndNeitherWhenEmpty(t *testing.T) {
	if !me.is("41790000042@s.whatsapp.net") || !me.is("111111111111111@lid") || me.is("222222222222222@lid") || me.is("not a jid") {
		t.Fatal("self matching")
	}
	if (Self{}).is("@s.whatsapp.net") || (Self{}).is("111111111111111@lid") {
		t.Fatal("an empty self must match nothing")
	}
}
