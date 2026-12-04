// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package contract

// The helper-to-Distill lines. Each constructor sets t; optional fields are omitted when empty.

type Self struct {
	Key        string `json:"key"`
	Name       string `json:"name,omitempty"`
	PhoneLast2 string `json:"phoneLast2"`
}

type Chat struct {
	Key   string `json:"key"`
	Kind  string `json:"kind"`
	Label string `json:"label,omitempty"`
}

type Sender struct {
	Key        string `json:"key"`
	Name       string `json:"name,omitempty"`
	NameSource string `json:"nameSource"`
	IsBot      bool   `json:"isBot"`
}

type Flags struct {
	Disappearing bool `json:"disappearing"`
	ViewOnce     bool `json:"viewOnce"`
	Restricted   bool `json:"restricted"`
	FromMe       bool `json:"fromMe"`
}

type Message struct {
	T             string `json:"t"`
	Seq           int64  `json:"seq"`
	ExternalID    string `json:"externalId"`
	Chat          Chat   `json:"chat"`
	Sender        Sender `json:"sender"`
	Context       string `json:"context"`
	SentUTC       string `json:"sentUtc"`
	ServerUTC     string `json:"serverUtc"`
	Flags         Flags  `json:"flags"`
	ContentKind   string `json:"contentKind"`
	PreviewSource string `json:"previewSource,omitempty"`
}

type Hello struct {
	T              string `json:"t"`
	Contract       string `json:"contract"`
	Network        string `json:"network"`
	HelperVersion  string `json:"helperVersion"`
	LibraryVersion string `json:"libraryVersion"`
	BuiltUTC       string `json:"builtUtc"`
}

type stateLine struct {
	T     string `json:"t"`
	State string `json:"state"`
	Until string `json:"until,omitempty"`
	Self  *Self  `json:"self,omitempty"`
}

type linkStepLine struct {
	T          string `json:"t"`
	Display    string `json:"display"`
	Data       string `json:"data"`
	ExpiresUTC string `json:"expiresUtc"`
}

type linkedLine struct {
	T    string `json:"t"`
	Self Self   `json:"self"`
}

type reasonLine struct {
	T      string `json:"t"`
	Reason string `json:"reason"`
}

type revokedLine struct {
	T          string `json:"t"`
	ExternalID string `json:"externalId"`
}

type drainedLine struct {
	T         string `json:"t"`
	Count     int    `json:"count"`
	Completed bool   `json:"completed"`
}

type heartbeatLine struct {
	T                    string `json:"t"`
	Connected            bool   `json:"connected"`
	LastServerTrafficUTC string `json:"lastServerTrafficUtc,omitempty"`
}

type unlinkedLine struct {
	T         string `json:"t"`
	Confirmed bool   `json:"confirmed"`
}

type errorLine struct {
	T    string `json:"t"`
	Code string `json:"code"`
}

type byeLine struct {
	T string `json:"t"`
}

func HelloLine(network, helperVersion, libraryVersion, builtUTC string) Hello {
	return Hello{T: TypeHello, Contract: Version, Network: network, HelperVersion: helperVersion, LibraryVersion: libraryVersion, BuiltUTC: builtUTC}
}

func StateLine(state, until string, self *Self) any {
	return stateLine{T: TypeState, State: state, Until: until, Self: self}
}

func LinkStepLine(display, data, expiresUTC string) any {
	return linkStepLine{T: TypeLinkStep, Display: display, Data: data, ExpiresUTC: expiresUTC}
}

func LinkedLine(self Self) any          { return linkedLine{T: TypeLinked, Self: self} }
func LinkFailedLine(reason string) any  { return reasonLine{T: TypeLinkFailed, Reason: reason} }
func RevokedLine(externalID string) any { return revokedLine{T: TypeRevoked, ExternalID: externalID} }

func DrainedLine(count int, completed bool) any {
	return drainedLine{T: TypeDrained, Count: count, Completed: completed}
}

func HeartbeatLine(connected bool, lastTrafficUTC string) any {
	return heartbeatLine{T: TypeHeartbeat, Connected: connected, LastServerTrafficUTC: lastTrafficUTC}
}

func UnlinkedLine(confirmed bool) any { return unlinkedLine{T: TypeUnlinked, Confirmed: confirmed} }
func ErrorLine(code string) any       { return errorLine{T: TypeError, Code: code} }
func ByeLine() any                    { return byeLine{T: TypeBye} }
