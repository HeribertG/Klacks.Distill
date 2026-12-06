// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Package zbridge is the io.Writer behind the Signal library's zerolog logger: it reads only the level, the message and a few
// routing fields of each line, turns warnings and errors into the fixed stderr codes, and reports keepalive traffic, outgoing
// WebSocket requests and message senders to its callbacks. No field content is ever written anywhere and no reference to the
// written bytes is kept. ForbiddenRequest judges each outgoing request (the tripwire) and Recent keeps the senders it may answer.
// Parameters: sink is the stderr sink, traffic the clock tick of an authed-socket keepalive, ws the
// outgoing-request hook (verb, path), seen the recent-sender hook.
//
// traffic, ws and seen must not be nil and must be goroutine-safe: the library calls them from its own goroutines, concurrently.
// The bridge sees Trace and Debug lines only while zerolog's global level stays at Trace (zerolog log.go:521 checks GlobalLevel
// before Write), so the helper must never call zerolog.SetGlobalLevel.
package zbridge

import (
	"encoding/json"
	"strings"

	"github.com/rs/zerolog"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/logsink"
)

const (
	// messageKeepalive is logged by web/signalwebsocket.go:416 (Trace) after each sent keepalive.
	messageKeepalive = "Sent keepalive"
	// messageRecovered is logged by web/signalwebsocket.go:414 (Debug) by the first good ping after a ping error.
	messageRecovered = "Recovered from ping error"
	// messageSendingRequest is logged before a frame is written: web/signalwebsocket.go:590 (Warn, request older than 10 s) and
	// :597 (Debug).
	messageSendingRequest = "Sending WS request"
	// messageDecrypted is logged by receiving.go:548 (Debug); its field sender_name is the sender's service id.
	messageDecrypted = "Decrypted message"
	// messageDecryptionError is logged by receiving.go:493-499 (Error); its field sender is the sender's service id.
	messageDecryptionError = "Decryption error with known sender"
	// socketAuthed is the websocket_type of the authenticated socket; the field is attached to the context logger at client.go:127
	// (authed) and :143 (unauthed).
	socketAuthed = "authed"
)

type levelOnly struct {
	Level string `json:"level"`
}

type messageOnly struct {
	Message string `json:"message"`
}

type head struct {
	Level      string `json:"level"`
	Message    string `json:"message"`
	Verb       string `json:"request_verb"`
	Path       string `json:"request_path"`
	WSType     string `json:"websocket_type"`
	SenderName string `json:"sender_name"`
	Sender     string `json:"sender"`
}

// Bridge is an io.Writer for zerolog.New.
type Bridge struct {
	sink    *logsink.Sink
	traffic func()
	ws      func(verb, path string)
	seen    func(id string)
}

// New returns a bridge that writes to sink and calls traffic, ws and seen as described in the package comment.
func New(sink *logsink.Sink, traffic func(), ws func(verb, path string), seen func(id string)) *Bridge {
	return &Bridge{sink: sink, traffic: traffic, ws: ws, seen: seen}
}

// Logger returns a zerolog logger that writes through the bridge and drops events below level.
func (b *Bridge) Logger(level zerolog.Level) zerolog.Logger { return zerolog.New(b).Level(level) }

// Write handles one zerolog line; it never fails and returns len(p) so zerolog never reports an error for a malformed line.
// A line whose routing fields have unexpected types still yields its warn or error code, but triggers no keepalive or sender
// callback; if it is a "Sending WS request" line, ws gets an empty verb and path, which the tripwire stops (fail closed: a request
// it cannot read must not leave). A line that does not decode at all is judged by its raw bytes: any line containing the message
// text counts as such a line. It is called concurrently and calls traffic, ws and seen concurrently.
func (b *Bridge) Write(p []byte) (int, error) {
	var h head
	if err := json.Unmarshal(p, &h); err != nil {
		var m messageOnly
		if err := json.Unmarshal(p, &m); err == nil && m.Message == messageSendingRequest ||
			err != nil && strings.Contains(string(p), messageSendingRequest) {
			b.ws("", "")
		}
		var l levelOnly
		if json.Unmarshal(p, &l) == nil {
			b.report(l.Level)
		}
		return len(p), nil
	}
	b.route(h)
	b.report(h.Level)
	return len(p), nil
}

func (b *Bridge) route(h head) {
	switch h.Message {
	case messageKeepalive, messageRecovered:
		if h.WSType == socketAuthed {
			b.traffic()
		}
	case messageSendingRequest:
		b.ws(h.Verb, h.Path)
	case messageDecrypted:
		if h.SenderName != "" {
			b.seen(h.SenderName)
		}
	case messageDecryptionError:
		if h.Sender != "" {
			b.seen(h.Sender)
		}
	}
}

func (b *Bridge) report(name string) {
	level, err := zerolog.ParseLevel(name)
	if err != nil {
		return
	}
	switch level {
	case zerolog.ErrorLevel, zerolog.FatalLevel, zerolog.PanicLevel:
		b.sink.Error(logsink.CodeLibraryError)
	case zerolog.WarnLevel:
		b.sink.WarnCode(logsink.CodeLibraryWarning)
	}
}
