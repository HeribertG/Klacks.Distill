// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package adapter

import (
	"bytes"
	"context"
	"fmt"
	"io"
	"sync"
	"testing"
	"time"

	"go.mau.fi/whatsmeow/proto/waCommon"
	"go.mau.fi/whatsmeow/proto/waE2E"
	"go.mau.fi/whatsmeow/types"
	"go.mau.fi/whatsmeow/types/events"
	"google.golang.org/protobuf/proto"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/contract"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/logsink"
)

var (
	clockNow   = time.Date(2026, 11, 28, 8, 0, 0, 0, time.UTC)
	testIDKey  = bytes.Repeat([]byte{7}, 32)
	ownerPN    = types.NewJID("99900000042", types.DefaultUserServer)
	ownerLID   = types.NewJID("111111111111111", types.HiddenUserServer)
	annaJID    = types.NewJID("999000000001", types.DefaultUserServer)
	groupJID   = types.NewJID("120363000000000001", types.GroupServer)
	testSelf   = Self{PN: ownerPN, LID: ownerLID}
	sentAt     = time.Date(2026, 11, 28, 7, 59, 0, 0, time.UTC)
	settleWait = 2 * time.Second
)

type recorder struct {
	mu            sync.Mutex
	calls         []string
	deliverResult bool
	onDeliver     func(ctx context.Context, m contract.Message)
	ctxs          []context.Context
	lastMessage   contract.Message
	inFlight      int
	peak          int
}

func newRecorder() *recorder { return &recorder{deliverResult: true} }

func (r *recorder) record(call string) {
	r.mu.Lock()
	r.calls = append(r.calls, call)
	r.mu.Unlock()
}

func (r *recorder) list() []string {
	r.mu.Lock()
	defer r.mu.Unlock()
	return append([]string(nil), r.calls...)
}

func (r *recorder) Deliver(ctx context.Context, m contract.Message) bool {
	r.mu.Lock()
	r.inFlight++
	r.peak = max(r.peak, r.inFlight)
	r.ctxs = append(r.ctxs, ctx)
	r.lastMessage = m
	hook := r.onDeliver
	result := r.deliverResult
	r.mu.Unlock()
	r.record(fmt.Sprintf("deliver %s kind=%s name=%s viewOnce=%t preview=%s", m.Context, m.ContentKind, m.Sender.Name, m.Flags.ViewOnce, m.PreviewSource))
	if hook != nil {
		hook(ctx, m)
	}
	r.mu.Lock()
	r.inFlight--
	r.mu.Unlock()
	return result
}

func (r *recorder) Revoked(_ string, direct bool) { r.record(fmt.Sprintf("revoked direct=%t", direct)) }
func (r *recorder) State(state string)            { r.record("state " + state) }
func (r *recorder) Terminal(state string, until time.Time) {
	if d := until.Sub(clockNow); d != 0 {
		r.record(fmt.Sprintf("terminal %s +%s", state, d))
		return
	}
	r.record("terminal " + state)
}
func (r *recorder) LinkStep(display, _ string, _ time.Time) { r.record("linkStep " + display) }
func (r *recorder) Linked(self contract.Self)               { r.record("linked last2=" + self.PhoneLast2) }
func (r *recorder) LinkFailed(reason string)                { r.record("linkFailed " + reason) }
func (r *recorder) QueueComplete()                          { r.record("queueComplete") }
func (r *recorder) Traffic(time.Time)                       { r.record("traffic") }

type fakeDirectory struct {
	mu          sync.Mutex
	calls       []string
	contactName string
	groupLabel  string
	panics      bool
}

func (d *fakeDirectory) record(call string) {
	d.mu.Lock()
	d.calls = append(d.calls, call)
	d.mu.Unlock()
}

func (d *fakeDirectory) list() []string {
	d.mu.Lock()
	defer d.mu.Unlock()
	return append([]string(nil), d.calls...)
}

func (d *fakeDirectory) ContactName(context.Context, types.JID) (string, string) {
	d.record("contactName")
	if d.panics {
		panic("directory failure")
	}
	return d.contactName, ""
}

func (d *fakeDirectory) GroupName(context.Context, types.JID) string {
	d.record("groupName")
	return d.groupLabel
}

func (d *fakeDirectory) Canonical(j types.JID) string { return j.User }

func waitFor(t *testing.T, cond func() bool) {
	t.Helper()
	deadline := time.Now().Add(settleWait)
	for !cond() {
		if time.Now().After(deadline) {
			t.Fatal("the condition never became true")
		}
		time.Sleep(time.Millisecond)
	}
}

func newTestAdapter(t *testing.T, ev *recorder, dir *fakeDirectory) *Adapter {
	t.Helper()
	a := New(logsink.New(io.Discard, func() time.Time { return clockNow }), func() time.Time { return clockNow })
	a.events, a.idKey, a.dir = ev, testIDKey, dir
	a.own = func() Self { return testSelf }
	t.Cleanup(a.stop)
	return a
}

func directInfo(id string) types.MessageInfo {
	return types.MessageInfo{
		MessageSource: types.MessageSource{Chat: annaJID, Sender: annaJID},
		ID:            id, Timestamp: sentAt, PushName: "Anna",
	}
}

func groupInfo(id string) types.MessageInfo {
	return types.MessageInfo{
		MessageSource: types.MessageSource{Chat: groupJID, Sender: annaJID, IsGroup: true},
		ID:            id, Timestamp: sentAt, PushName: "Anna",
	}
}

func text(body string) *waE2E.Message { return &waE2E.Message{Conversation: proto.String(body)} }

func directText(id, body string) *events.Message {
	return &events.Message{Info: directInfo(id), Message: text(body)}
}

func groupChatter(id string) *events.Message {
	return &events.Message{Info: groupInfo(id), Message: text("chatter")}
}

func groupMention(id string) *events.Message {
	return &events.Message{Info: groupInfo(id), Message: &waE2E.Message{ExtendedTextMessage: &waE2E.ExtendedTextMessage{
		Text:        proto.String("@owner"),
		ContextInfo: &waE2E.ContextInfo{MentionedJID: []string{ownerLID.String()}},
	}}}
}

func revoke(info types.MessageInfo, targetID string) *events.Message {
	return &events.Message{Info: info, Message: &waE2E.Message{ProtocolMessage: &waE2E.ProtocolMessage{
		Type: waE2E.ProtocolMessage_REVOKE.Enum(), Key: &waCommon.MessageKey{ID: proto.String(targetID)},
	}}}
}
