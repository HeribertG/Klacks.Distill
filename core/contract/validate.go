// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package contract

import (
	"errors"
	"regexp"
	"time"
	"unicode/utf8"
)

var (
	ErrInvalidMessage = errors.New("invalid message")

	keyPattern        = regexp.MustCompile(`^[A-Z2-7]{26}$`)
	externalIDPattern = regexp.MustCompile(`^[A-Z2-7]{26}:([0-9A-Za-z]{1,64}|[1-9][0-9]{0,18})$`)
	nameSources       = map[string]bool{NameContact: true, NamePush: true, NameProfile: true, NameBusiness: true, NameNone: true}
	contentKinds      = map[string]bool{KindText: true, KindPhoto: true, KindVideo: true, KindVoice: true, KindFile: true, KindSticker: true, KindPoll: true, KindLocation: true, KindOther: true}
)

// ValidateMessage refuses every message line the helper-to-Distill schema or the contract's rules refuse, and fromMe.
func ValidateMessage(m Message) error {
	switch {
	case !externalIDPattern.MatchString(m.ExternalID),
		!keyPattern.MatchString(m.Chat.Key), !keyPattern.MatchString(m.Sender.Key),
		m.Chat.Kind == ChatDirect && m.Context != ContextDirect,
		m.Chat.Kind == ChatGroup && m.Context != ContextMention && m.Context != ContextReply,
		m.Chat.Kind != ChatDirect && m.Chat.Kind != ChatGroup,
		utf8.RuneCountInString(m.Chat.Label) > MaxLabelRunes, utf8.RuneCountInString(m.Sender.Name) > MaxLabelRunes,
		!nameSources[m.Sender.NameSource], !contentKinds[m.ContentKind],
		utf8.RuneCountInString(m.PreviewSource) > MaxPreviewRunes, !utf8.ValidString(m.PreviewSource),
		!isUTC(m.SentUTC), !isUTC(m.ServerUTC), m.Flags.FromMe:
		return ErrInvalidMessage
	}
	return nil
}

func ValidKey(key string) bool               { return keyPattern.MatchString(key) }
func ValidExternalID(externalID string) bool { return externalIDPattern.MatchString(externalID) }

func isUTC(s string) bool {
	parsed, err := time.Parse(utcLayout, s)
	return err == nil && FormatUTC(parsed) == s
}
