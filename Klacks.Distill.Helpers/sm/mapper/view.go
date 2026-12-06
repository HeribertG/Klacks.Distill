// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Package mapper decides which Signal messages become contract message lines (design D13), from a neutral view.
// It imports no Signal library, so its tests run without cgo.
package mapper

import "time"

const Network = "signal"

// View is one received Signal message with what the rules need. GroupID is empty for a direct message. Kind is empty for
// what is no note (reaction, typing, and every edit: an edit carries a new timestamp, so a note for it would be a duplicate, D13/L7). DeleteTargetMs is set for a remote deletion and names the sent
// time of the deleted message. MentionsSelf and QuotesSelf are about the linked account only. MessageRequest marks a sender the
// owner has not accepted yet; it changes nothing (D13: a stranger's message is a direct message) and is kept so that a later rule
// is a conscious change. ContactName is the adapter's contact name with the nickname already folded in; ProfileName is the
// name the sender chose. Received is the time the helper received the message; Decide falls back to its now argument if it is zero.
type View struct {
	SenderACI      string
	GroupID        string
	FromMe         bool
	SentMs         uint64
	Received       time.Time
	Text           string
	Kind           string
	DeleteTargetMs uint64
	MentionsSelf   bool
	QuotesSelf     bool
	Disappearing   bool
	ViewOnce       bool
	MessageRequest bool
	ContactName    string
	ProfileName    string
	GroupLabel     string
}
