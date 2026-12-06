// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package mapper

import (
	"regexp"
	"strconv"
	"time"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/contract"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/ids"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/preview"
)

// maxMs is 9999-12-31T23:59:59.999Z, the last millisecond the contract's utc pattern can write.
const maxMs = 253402300799999

var phoneLikeName = regexp.MustCompile(`^[+0-9 ()./-]{6,}$`)

// Decide applies the rules of design D13 to one view and returns the message line to deliver, if any. idKey keys the opaque ids
// of the contract; now stands in for Received when the view has none.
func Decide(v View, idKey []byte, now time.Time) (contract.Message, bool) {
	if v.FromMe || v.DeleteTargetMs != 0 || v.Kind == "" || v.SenderACI == "" || !validMs(v.SentMs) {
		return contract.Message{}, false
	}
	group := v.GroupID != ""
	context := contract.ContextDirect
	if group {
		switch {
		case v.MentionsSelf:
			context = contract.ContextMention
		case v.QuotesSelf:
			context = contract.ContextReply
		default:
			return contract.Message{}, false
		}
	}
	senderKey := ids.Key(idKey, Network, v.SenderACI)
	chatKey := senderKey
	name, source := senderName(v)
	label, kind := name, contract.ChatDirect
	if group {
		chatKey = ids.Key(idKey, Network, v.GroupID)
		label, kind = preview.Cut(v.GroupLabel, contract.MaxLabelRunes), contract.ChatGroup
	}
	contentKind, text := v.Kind, preview.Cut(v.Text, contract.MaxPreviewRunes)
	if v.Disappearing || v.ViewOnce {
		contentKind, text = contract.KindOther, ""
	}
	received := v.Received
	if received.IsZero() {
		received = now
	}
	return contract.Message{
		ExternalID: externalID(senderKey, v.SentMs),
		Chat:       contract.Chat{Key: chatKey, Kind: kind, Label: label},
		Sender:     contract.Sender{Key: senderKey, Name: name, NameSource: source},
		Context:    context, SentUTC: contract.FormatUTC(time.UnixMilli(int64(v.SentMs))), ServerUTC: contract.FormatUTC(received),
		Flags:       contract.Flags{Disappearing: v.Disappearing, ViewOnce: v.ViewOnce},
		ContentKind: contentKind, PreviewSource: text,
	}, true
}

// Revocation is a remote deletion the adapter may forward: the external id of the removed note, and whether the chat is direct
// (core/session forwards a revoke of a direct chat at once and of a group only if the note was acked).
type Revocation struct {
	ExternalID string
	Direct     bool
}

// Revoke returns the revocation a remote deletion causes; only the sender can delete, so the id is keyed by the deleting sender.
func Revoke(v View, idKey []byte) (Revocation, bool) {
	if v.FromMe || v.SenderACI == "" || !validMs(v.DeleteTargetMs) {
		return Revocation{}, false
	}
	return Revocation{ExternalID: externalID(ids.Key(idKey, Network, v.SenderACI), v.DeleteTargetMs), Direct: v.GroupID == ""}, true
}

func validMs(ms uint64) bool { return ms != 0 && ms <= maxMs }

func externalID(senderKey string, ms uint64) string {
	return senderKey + ":" + strconv.FormatUint(ms, 10)
}

func senderName(v View) (string, string) {
	for _, c := range []struct{ name, source string }{
		{v.ContactName, contract.NameContact}, {v.ProfileName, contract.NameProfile},
	} {
		if c.name != "" && !phoneLikeName.MatchString(c.name) {
			return preview.Cut(c.name, contract.MaxLabelRunes), c.source
		}
	}
	return "", contract.NameNone
}
