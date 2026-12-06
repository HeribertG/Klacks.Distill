// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package adapter

import (
	"strings"
	"time"

	"github.com/google/uuid"
	"go.mau.fi/mautrix-signal/pkg/signalmeow/events"
	"go.mau.fi/mautrix-signal/pkg/signalmeow/protobuf/signalpb"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/contract"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/sm/mapper"
)

const (
	imageTypePrefix = "image/"
	videoTypePrefix = "video/"
	audioTypePrefix = "audio/"

	longTextContentType = "text/x-signal-plain"
)

// extract turns a signalmeow chat event into the mapper's view. It reports false for what is no message (typing, an unknown
// content, a group message without a chat identifier). own is the linked account's ACI: only it counts for mention and quote.
// An edit yields a view without a Kind: it carries a new timestamp, so a note for it would be a duplicate (design D13, L7).
// The edit keeps its own timestamp in SentMs on purpose; no note is made for edits, so it is never used as an id.
// Names are not filled here.
func extract(ev *events.ChatEvent, own uuid.UUID, now time.Time) (mapper.View, bool) {
	if ev == nil {
		return mapper.View{}, false
	}
	switch c := ev.Event.(type) {
	case *signalpb.DataMessage:
		if c == nil {
			return mapper.View{}, false
		}
		return viewOf(ev.Info, c, own, now)
	case *signalpb.EditMessage:
		if c.GetDataMessage() == nil {
			return mapper.View{}, false
		}
		v, ok := viewOf(ev.Info, c.GetDataMessage(), own, now)
		v.Kind = ""
		return v, ok
	}
	return mapper.View{}, false
}

func viewOf(info events.MessageInfo, dm *signalpb.DataMessage, own uuid.UUID, now time.Time) (mapper.View, bool) {
	v := mapper.View{
		FromMe:         own != uuid.Nil && info.Sender == own,
		SentMs:         dm.GetTimestamp(),
		Received:       now,
		Text:           dm.GetBody(),
		Disappearing:   dm.GetExpireTimer() > 0,
		ViewOnce:       dm.GetIsViewOnce(),
		DeleteTargetMs: dm.GetDelete().GetTargetSentTimestamp(),
	}
	if info.Sender != uuid.Nil {
		v.SenderACI = info.Sender.String()
	}
	if dm.GetGroupV2() != nil {
		if info.ChatID == "" {
			return mapper.View{}, false
		}
		v.GroupID = info.ChatID
	}
	v.MentionsSelf = mentionsOwn(dm.GetBodyRanges(), own)
	v.QuotesSelf = isOwn(dm.GetQuote().GetAuthorAci(), dm.GetQuote().GetAuthorAciBinary(), own)
	v.Kind = kindOf(dm)
	return v, true
}

func mentionsOwn(ranges []*signalpb.BodyRange, own uuid.UUID) bool {
	for _, r := range ranges {
		if isOwn(r.GetMentionAci(), r.GetMentionAciBinary(), own) {
			return true
		}
	}
	return false
}

func isOwn(text string, binary []byte, own uuid.UUID) bool {
	if own == uuid.Nil {
		return false
	}
	if id, err := uuid.Parse(text); err == nil && id == own {
		return true
	}
	id, err := uuid.FromBytes(binary)
	return err == nil && id == own
}

func kindOf(dm *signalpb.DataMessage) string {
	switch {
	case dm.GetReaction() != nil || dm.GetDelete() != nil:
		return ""
	case dm.GetSticker() != nil:
		return contract.KindSticker
	case firstMedia(dm) != nil:
		return attachmentKind(firstMedia(dm))
	case dm.GetPollCreate() != nil:
		return contract.KindPoll
	case len(dm.GetContact()) > 0:
		return contract.KindOther
	case dm.GetBody() != "":
		return contract.KindText
	}
	return ""
}

// firstMedia returns the first attachment that is not the long-text carrier: Signal sends a body over about 2000 bytes as a
// truncated Body plus an attachment of type longTextContentType, which is text and no media.
func firstMedia(dm *signalpb.DataMessage) *signalpb.AttachmentPointer {
	for _, a := range dm.GetAttachments() {
		if !strings.EqualFold(a.GetContentType(), longTextContentType) {
			return a
		}
	}
	return nil
}

func attachmentKind(a *signalpb.AttachmentPointer) string {
	mime := strings.ToLower(a.GetContentType())
	switch {
	case strings.HasPrefix(mime, imageTypePrefix):
		return contract.KindPhoto
	case strings.HasPrefix(mime, videoTypePrefix):
		return contract.KindVideo
	case strings.HasPrefix(mime, audioTypePrefix) && a.GetFlags()&uint32(signalpb.AttachmentPointer_VOICE_MESSAGE) != 0:
		return contract.KindVoice
	}
	return contract.KindFile
}
