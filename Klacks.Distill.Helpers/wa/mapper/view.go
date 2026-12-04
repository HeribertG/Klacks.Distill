// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Package mapper decides which WhatsApp messages become contract message lines (design D13), from a neutral view.
package mapper

import "time"

const (
	ServerUser       = "s.whatsapp.net"
	ServerLID        = "lid"
	ServerGroup      = "g.us"
	ServerBroadcast  = "broadcast"
	ServerNewsletter = "newsletter"
	ServerBot        = "bot"
	StatusUser       = "status"
	Network          = "whatsapp"
)

// View is one received message with everything the rules need; canonical ids are already LID-preferred (D11).
// MentionsSelf and RepliesToSelf are about the linked account only; GroupMentioned is a mention of everyone and never counts.
// Kind is empty for everything that is no note (reaction, protocol message, edit); RevokeTargetID is set for a deletion.
type View struct {
	ChatCanonical   string
	ChatServer      string
	SenderCanonical string
	SenderIsBot     bool
	FromMe          bool
	MessageID       string
	Sent, Received  time.Time
	Text            string
	Kind            string
	RevokeTargetID  string
	MentionsSelf    bool
	GroupMentioned  bool
	RepliesToSelf   bool
	Disappearing    bool
	ViewOnce        bool
	Restricted      bool
	ContactName     string
	PushName        string
	BusinessName    string
	GroupLabel      string
}
