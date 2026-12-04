// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Package adapter connects whatsmeow to the session engine. extract.go turns a library message event into a mapper view.
package adapter

import (
	"time"

	"go.mau.fi/whatsmeow/proto/waE2E"
	"go.mau.fi/whatsmeow/types"
	"go.mau.fi/whatsmeow/types/events"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/contract"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/wa/mapper"
)

// Self holds the own account's phone-number JID and LID (either may be empty).
type Self struct{ PN, LID types.JID }

func (s Self) is(jidText string) bool {
	j, err := types.ParseJID(jidText)
	if err != nil {
		return false
	}
	u := j.ToNonAD()
	return (!s.PN.IsEmpty() && u.User == s.PN.User && u.Server == s.PN.Server) ||
		(!s.LID.IsEmpty() && u.User == s.LID.User && u.Server == s.LID.Server)
}

// Extract builds the view of a message event; canon returns the LID-preferred canonical user of a JID (D11).
func Extract(e *events.Message, self Self, canon func(types.JID) string) mapper.View {
	m := e.Message
	text, kind, ctx := content(m)
	v := mapper.View{
		ChatCanonical: canon(e.Info.Chat), ChatServer: e.Info.Chat.Server,
		SenderCanonical: canon(e.Info.Sender), SenderIsBot: e.Info.Sender.Server == types.BotServer,
		FromMe: e.Info.IsFromMe, MessageID: string(e.Info.ID), Sent: e.Info.Timestamp, Received: time.Now(),
		Text: text, Kind: kind, PushName: e.Info.PushName,
		GroupMentioned: e.IsGroupMentioned,
		Disappearing:   e.IsEphemeral || ctx.GetExpiration() > 0,
		ViewOnce:       e.IsViewOnce || e.IsViewOnceV2 || e.IsViewOnceV2Extension || viewOnceMedia(m),
		Restricted:     m.GetMessageContextInfo().GetLimitSharing().GetSharingLimited() || m.GetMessageContextInfo().GetLimitSharingV2().GetSharingLimited(),
	}
	if e.IsEdit {
		v.Kind = ""
	}
	if pm := m.GetProtocolMessage(); pm != nil {
		v.Kind = ""
		if pm.GetType() == waE2E.ProtocolMessage_REVOKE {
			v.RevokeTargetID = pm.GetKey().GetID()
		}
	}
	for _, j := range ctx.GetMentionedJID() {
		if self.is(j) {
			v.MentionsSelf = true
		}
	}
	v.RepliesToSelf = ctx.GetParticipant() != "" && self.is(ctx.GetParticipant())
	return v
}

func content(m *waE2E.Message) (string, string, *waE2E.ContextInfo) {
	switch {
	case m.GetConversation() != "":
		return m.GetConversation(), contract.KindText, nil
	case m.GetExtendedTextMessage() != nil:
		x := m.GetExtendedTextMessage()
		return x.GetText(), contract.KindText, x.GetContextInfo()
	case m.GetImageMessage() != nil:
		x := m.GetImageMessage()
		return x.GetCaption(), contract.KindPhoto, x.GetContextInfo()
	case m.GetVideoMessage() != nil:
		x := m.GetVideoMessage()
		return x.GetCaption(), contract.KindVideo, x.GetContextInfo()
	case m.GetAudioMessage() != nil:
		x := m.GetAudioMessage()
		if x.GetPTT() {
			return "", contract.KindVoice, x.GetContextInfo()
		}
		return "", contract.KindFile, x.GetContextInfo()
	case m.GetDocumentMessage() != nil:
		x := m.GetDocumentMessage()
		return x.GetCaption(), contract.KindFile, x.GetContextInfo()
	case m.GetStickerMessage() != nil:
		return "", contract.KindSticker, m.GetStickerMessage().GetContextInfo()
	case pollOf(m) != nil:
		return "", contract.KindPoll, pollOf(m).GetContextInfo()
	case m.GetPollCreationMessageV4() != nil:
		return "", contract.KindPoll, nil
	case m.GetLocationMessage() != nil:
		return "", contract.KindLocation, m.GetLocationMessage().GetContextInfo()
	case m.GetLiveLocationMessage() != nil:
		return "", contract.KindLocation, m.GetLiveLocationMessage().GetContextInfo()
	case m.GetContactMessage() != nil:
		return "", contract.KindOther, m.GetContactMessage().GetContextInfo()
	case m.GetContactsArrayMessage() != nil:
		return "", contract.KindOther, m.GetContactsArrayMessage().GetContextInfo()
	}
	return "", "", nil
}

func pollOf(m *waE2E.Message) *waE2E.PollCreationMessage {
	for _, p := range []*waE2E.PollCreationMessage{
		m.GetPollCreationMessage(), m.GetPollCreationMessageV2(), m.GetPollCreationMessageV3(),
		m.GetPollCreationMessageV5(), m.GetPollCreationMessageV6(),
	} {
		if p != nil {
			return p
		}
	}
	return nil
}

func viewOnceMedia(m *waE2E.Message) bool {
	return m.GetImageMessage().GetViewOnce() || m.GetVideoMessage().GetViewOnce() || m.GetAudioMessage().GetViewOnce()
}
