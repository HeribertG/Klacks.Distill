// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package contract

const (
	Version             = "1.0"
	Major               = 1
	MaxLineBytes        = 65536
	DefaultDrainSeconds = 90
	MaxDrainSeconds     = 600
	MaxLabelRunes       = 200
	MaxPreviewRunes     = 600
	MaxDeviceNameRunes  = 64

	TypeHello      = "hello"
	TypeState      = "state"
	TypeLinkStep   = "linkStep"
	TypeLinked     = "linked"
	TypeLinkFailed = "linkFailed"
	TypeMessage    = "message"
	TypeRevoked    = "revoked"
	TypeDrained    = "drained"
	TypeHeartbeat  = "heartbeat"
	TypeUnlinked   = "unlinked"
	TypeError      = "error"
	TypeBye        = "bye"

	CmdStart      = "start"
	CmdLink       = "link"
	CmdCancelLink = "cancelLink"
	CmdConnect    = "connect"
	CmdDisconnect = "disconnect"
	CmdAck        = "ack"
	CmdNack       = "nack"
	CmdConfigure  = "configure"
	CmdStatus     = "status"
	CmdUnlink     = "unlink"
	CmdShutdown   = "shutdown"

	StateNotLinked   = "notLinked"
	StateLinking     = "linking"
	StateIdle        = "idle"
	StateConnecting  = "connecting"
	StateConnected   = "connected"
	StateOutdated    = "outdated"
	StateLoggedOut   = "loggedOut"
	StateTempBanned  = "tempBanned"
	StateKeysInUse   = "keysInUse"
	StatePrimaryIdle = "primaryIdle"
	StateUnreachable = "unreachable"

	LinkExpired         = "expired"
	LinkCancelled       = "cancelled"
	LinkBusinessAccount = "businessAccount"
	LinkNetworkRefused  = "networkRefused"
	LinkOutdated        = "outdated"

	ErrCodeUnknownCommand   = "unknownCommand"
	ErrCodeBadCommand       = "badCommand"
	ErrCodeNotStarted       = "notStarted"
	ErrCodeStoreLocked      = "storeLocked"
	ErrCodeStoreUnreadable  = "storeUnreadable"
	ErrCodeStoreModeTooWide = "storeModeTooWide"
	ErrCodeInternal         = "internal"

	ChatDirect     = "direct"
	ChatGroup      = "group"
	ContextDirect  = "directMessage"
	ContextMention = "mention"
	ContextReply   = "reply"
	NameContact    = "contact"
	NamePush       = "push"
	NameProfile    = "profile"
	NameBusiness   = "business"
	NameNone       = "none"
	KindText       = "text"
	KindPhoto      = "photo"
	KindVideo      = "video"
	KindVoice      = "voice"
	KindFile       = "file"
	KindSticker    = "sticker"
	KindPoll       = "poll"
	KindLocation   = "location"
	KindOther      = "other"

	ModeDrain       = "drain"
	ModeStay        = "stay"
	NackInvalid     = "invalid"
	NackStorage     = "storage"
	NackAccountGone = "accountGone"
	LinkQR          = "qr"
	LinkCode        = "code"
	LogWarning      = "warning"
	LogError        = "error"
)
