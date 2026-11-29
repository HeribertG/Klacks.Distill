// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package logsink

// Code is one of the contract's fixed stderr codes; no other value can be written.
type Code string

const (
	CodeStarted        Code = "started"
	CodeStoreOpened    Code = "storeOpened"
	CodeStoreError     Code = "storeError"
	CodeConnected      Code = "connected"
	CodeDisconnected   Code = "disconnected"
	CodeDrainCompleted Code = "drainCompleted"
	CodeDrainTimeout   Code = "drainTimeout"
	CodeLinkStarted    Code = "linkStarted"
	CodeLinkFailed     Code = "linkFailed"
	CodeUnlinked       Code = "unlinked"
	CodeOutdated       Code = "outdated"
	CodeLoggedOut      Code = "loggedOut"
	CodeTempBanned     Code = "tempBanned"
	CodeKeysInUse      Code = "keysInUse"
	CodePrimaryIdle    Code = "primaryIdle"
	CodeAckTimeout     Code = "ackTimeout"
	CodeNackReceived   Code = "nackReceived"
	CodeProtocolError  Code = "protocolError"
	CodeLibraryWarning Code = "libraryWarning"
	CodeLibraryError   Code = "libraryError"
)

type Level int

const (
	LevelInfo Level = iota
	LevelWarning
	LevelError
)
