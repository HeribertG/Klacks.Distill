// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package mapper

import (
	"regexp"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/contract"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/ids"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/preview"
)

var (
	messageIDPattern = regexp.MustCompile(`^[0-9A-Za-z]{1,64}$`)
	phoneLikeName    = regexp.MustCompile(`^[+0-9 ()./-]{6,}$`)
)

// Decision is what the adapter does with a view: deliver Message, forward a revoke, or nothing.
type Decision struct {
	Deliver          bool
	Message          contract.Message
	RevokeExternalID string
	RevokeDirect     bool
}

// Decide applies the rules of design D13 to one view; idKey keys the opaque ids of the contract.
func Decide(v View, idKey []byte) Decision {
	if v.FromMe || v.ChatServer == ServerNewsletter || (v.ChatServer == ServerBroadcast && v.ChatCanonical == StatusUser) {
		return Decision{}
	}
	group := v.ChatServer == ServerGroup
	chatKey := ids.Key(idKey, Network, v.ChatCanonical)
	if v.RevokeTargetID != "" {
		if !messageIDPattern.MatchString(v.RevokeTargetID) {
			return Decision{}
		}
		return Decision{RevokeExternalID: chatKey + ":" + v.RevokeTargetID, RevokeDirect: !group}
	}
	if v.Kind == "" || !messageIDPattern.MatchString(v.MessageID) {
		return Decision{}
	}
	context := contract.ContextDirect
	if group {
		switch {
		case v.MentionsSelf:
			context = contract.ContextMention
		case v.RepliesToSelf:
			context = contract.ContextReply
		default:
			return Decision{}
		}
	}
	name, source := senderName(v)
	label := name
	kind := contract.ChatDirect
	if group {
		label, kind = preview.Cut(v.GroupLabel, contract.MaxLabelRunes), contract.ChatGroup
	}
	contentKind, text := v.Kind, preview.Cut(v.Text, contract.MaxPreviewRunes)
	if v.Disappearing || v.ViewOnce {
		contentKind, text = contract.KindOther, ""
	}
	if v.Restricted {
		text = ""
	}
	return Decision{Deliver: true, Message: contract.Message{
		ExternalID: chatKey + ":" + v.MessageID,
		Chat:       contract.Chat{Key: chatKey, Kind: kind, Label: label},
		Sender:     contract.Sender{Key: ids.Key(idKey, Network, v.SenderCanonical), Name: name, NameSource: source, IsBot: v.SenderIsBot},
		Context:    context, SentUTC: contract.FormatUTC(v.Sent), ServerUTC: contract.FormatUTC(v.Received),
		Flags:       contract.Flags{Disappearing: v.Disappearing, ViewOnce: v.ViewOnce, Restricted: v.Restricted},
		ContentKind: contentKind, PreviewSource: text,
	}}
}

func senderName(v View) (string, string) {
	for _, c := range []struct{ name, source string }{
		{v.ContactName, contract.NameContact}, {v.PushName, contract.NamePush}, {v.BusinessName, contract.NameBusiness},
	} {
		if c.name != "" && !phoneLikeName.MatchString(c.name) {
			return preview.Cut(c.name, contract.MaxLabelRunes), c.source
		}
	}
	return "", contract.NameNone
}
