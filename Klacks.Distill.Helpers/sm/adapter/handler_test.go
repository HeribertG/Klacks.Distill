// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package adapter

import (
	"context"
	"errors"
	"strings"
	"testing"
	"time"

	"github.com/google/uuid"
	"go.mau.fi/mautrix-signal/pkg/signalmeow/events"
	"go.mau.fi/mautrix-signal/pkg/signalmeow/protobuf/signalpb"
	"go.mau.fi/mautrix-signal/pkg/signalmeow/types"
)

func directText(sender uuid.UUID) *events.ChatEvent {
	return dmEvent(sender, sender.String(), &signalpb.DataMessage{Body: str("hello")})
}

func groupText(sender uuid.UUID, mention bool) *events.ChatEvent {
	dm := &signalpb.DataMessage{Body: str("hi all"), GroupV2: groupV2()}
	if mention {
		dm.BodyRanges = []*signalpb.BodyRange{mentionOf(ownACI.String())}
	}
	return dmEvent(sender, groupChat, dm)
}

func deletion(sender uuid.UUID, chat string, group bool) *events.ChatEvent {
	dm := &signalpb.DataMessage{Delete: &signalpb.DataMessage_Delete{TargetSentTimestamp: u64(sentMs - 1000)}}
	if group {
		dm.GroupV2 = groupV2()
	}
	return dmEvent(sender, chat, dm)
}

func TestHandlerTable(t *testing.T) {
	tests := []struct {
		name  string
		setup func(ta *testAdapter)
		evt   events.SignalEvent
		want  bool
		calls string
	}{
		{"direct text is delivered with the local contact name", func(ta *testAdapter) {
			ta.look.recipients[peerACI] = &types.Recipient{ACI: peerACI, ContactName: "Anna"}
		}, directText(peerACI), true, "deliver direct directMessage name=Anna source=contact label=Anna"},
		{"nickname stands in for a missing contact name", func(ta *testAdapter) {
			ta.look.recipients[peerACI] = &types.Recipient{ACI: peerACI, Nickname: "Annie", Profile: types.Profile{Name: "Anna P"}}
		}, directText(peerACI), true, "deliver direct directMessage name=Annie source=contact label=Annie"},
		{"profile name when there is no contact name", func(ta *testAdapter) {
			ta.look.recipients[peerACI] = &types.Recipient{ACI: peerACI, Profile: types.Profile{Name: "Anna P"}}
		}, directText(peerACI), true, "deliver direct directMessage name=Anna P source=profile label=Anna P"},
		{"a phone-number-looking name is dropped", func(ta *testAdapter) {
			ta.look.recipients[peerACI] = &types.Recipient{ACI: peerACI, ContactName: "+41 79 123 45 67"}
		}, directText(peerACI), true, "deliver direct directMessage name= source=none label="},
		{"group text without a mention is not delivered", nil, groupText(peerACI, false), true, ""},
		{"group mention is delivered with the group label", func(ta *testAdapter) {
			ta.look.groupTitle = "Team"
			ta.look.recipients[peerACI] = &types.Recipient{ACI: peerACI, ContactName: "Anna"}
		}, groupText(peerACI, true), true, "deliver group mention name=Anna source=contact label=Team"},
		{"a blocked sender's group mention is acked, not delivered", func(ta *testAdapter) {
			ta.look.recipients[peerACI] = &types.Recipient{ACI: peerACI, ContactName: "Anna", Blocked: true}
		}, groupText(peerACI, true), true, ""},
		{"own sync transcript is not delivered", nil, directText(ownACI), true, ""},
		{"direct deletion is revoked as direct", nil, deletion(peerACI, peerACI.String(), false), true, "revoked direct=true"},
		{"group deletion is revoked as group", nil, deletion(peerACI, groupChat, true), true, "revoked direct=false"},
		{"a blocked sender's deletion still goes through", func(ta *testAdapter) {
			ta.look.recipients[peerACI] = &types.Recipient{ACI: peerACI, Blocked: true}
		}, deletion(peerACI, groupChat, true), true, "revoked direct=false"},
		{"decryption error is acked", nil, &events.DecryptionError{Sender: peerACI, Err: errors.New("bad mac"), Timestamp: sentMs}, true, ""},
		{"queue empty completes the queue", nil, &events.QueueEmpty{}, true, "queueComplete"},
		{"logged out is terminal", nil, &events.LoggedOut{}, true, "terminal loggedOut"},
		{"primary device seen is connected again", nil, &events.PrimaryDeviceSeen{}, true, "state connected"},
		{"a receipt is only traffic", nil, &events.Receipt{Sender: peerACI}, true, ""},
		{"typing is only traffic", nil, dmEventTyping(peerACI), true, ""},
	}
	for _, tt := range tests {
		t.Run(tt.name, func(t *testing.T) {
			ta := newTestAdapter(t)
			if tt.setup != nil {
				tt.setup(ta)
			}
			if got := ta.handle(tt.evt); got != tt.want {
				t.Fatalf("handle = %t, want %t", got, tt.want)
			}
			if got := joined(ta.rec.list()); got != tt.calls {
				t.Fatalf("calls %q, want %q", got, tt.calls)
			}
			if ta.rec.count("traffic") != 1 {
				t.Fatalf("traffic ticks = %d, want 1", ta.rec.count("traffic"))
			}
		})
	}
}

func dmEventTyping(sender uuid.UUID) *events.ChatEvent {
	return &events.ChatEvent{Info: events.MessageInfo{Sender: sender, ChatID: sender.String()}, Event: &signalpb.TypingMessage{}}
}

func TestAMessageThatIsNeverDeliveredCostsNoLookup(t *testing.T) {
	ta := newTestAdapter(t)
	ta.handle(groupText(peerACI, false))
	ta.handle(directText(ownACI))
	for _, kind := range []string{"recipient", "contact", "group"} {
		if n := ta.look.reads0(kind); n != 0 {
			t.Fatalf("%s reads = %d, want 0", kind, n)
		}
	}
}

func TestTheProfileIsFetchedOnlyWithoutALocalNameAndOncePerDay(t *testing.T) {
	ta := newTestAdapter(t)
	ta.look.fetched[peerACI] = &types.Recipient{ACI: peerACI, Profile: types.Profile{Name: "Fetched"}}
	ta.handle(directText(peerACI))
	if got := ta.rec.lastMessage.Sender.Name; got != "Fetched" {
		t.Fatalf("name %q, want the fetched profile name", got)
	}
	ta.handle(directText(peerACI))
	ta.clock.advance(contactLookupInterval - time.Minute)
	ta.handle(directText(peerACI))
	if n := ta.look.reads0("contact"); n != 1 {
		t.Fatalf("contact fetches = %d within a day, want 1", n)
	}
	ta.clock.advance(2 * time.Minute)
	ta.handle(directText(peerACI))
	if n := ta.look.reads0("contact"); n != 2 {
		t.Fatalf("contact fetches = %d after a day, want 2", n)
	}

	ta.look.recipients[otherACI] = &types.Recipient{ACI: otherACI, ContactName: "Local"}
	ta.handle(directText(otherACI))
	if n := ta.look.reads0("contact"); n != 2 {
		t.Fatalf("a sender with a local name was fetched (%d fetches)", n)
	}
}

func TestTheGroupLabelIsCachedADayAndAFailureTenMinutes(t *testing.T) {
	ta := newTestAdapter(t)
	ta.look.groupErr = errors.New("offline")
	ta.handle(groupText(peerACI, true))
	ta.clock.advance(groupFailureRetry - time.Second)
	ta.handle(groupText(peerACI, true))
	if n := ta.look.reads0("group"); n != 1 {
		t.Fatalf("group reads = %d inside the failure window, want 1", n)
	}
	ta.look.mu.Lock()
	ta.look.groupErr, ta.look.groupTitle = nil, "Team"
	ta.look.mu.Unlock()
	ta.clock.advance(2 * time.Second)
	ta.handle(groupText(peerACI, true))
	if got := ta.rec.lastMessage.Chat.Label; got != "Team" {
		t.Fatalf("label %q, want Team", got)
	}
	ta.clock.advance(groupLabelTTL - time.Minute)
	ta.handle(groupText(peerACI, true))
	if n := ta.look.reads0("group"); n != 2 {
		t.Fatalf("group reads = %d inside a day, want 2", n)
	}
}

func TestAMessageRequestIsMarkedFromTheLoadedRecipient(t *testing.T) {
	ta := newTestAdapter(t)
	whitelisted := false
	ta.look.recipients[peerACI] = &types.Recipient{ACI: peerACI, ContactName: "Anna", Whitelisted: &whitelisted}
	v, _ := extract(directText(peerACI), ownACI, adapterNow)
	r, _ := ta.names.local(ta.ctx, peerACI)
	ta.names.fill(ta.ctx, &v, peerACI, r)
	if !v.MessageRequest {
		t.Fatal("a recipient that is not whitelisted is no message request")
	}
	if n := ta.look.reads0("recipient"); n != 1 {
		t.Fatalf("recipient reads = %d, want 1 (no extra lookup)", n)
	}
}

func TestAPanicIsAckedWithAProtocolError(t *testing.T) {
	ta := newTestAdapter(t)
	ta.names.l.recipient = func(_ context.Context, _ uuid.UUID) (*types.Recipient, error) { panic("boom") }
	if !ta.handle(directText(peerACI)) {
		t.Fatal("a panic must be answered with true")
	}
	if !strings.Contains(ta.stderr.String(), "protocolError") {
		t.Fatalf("stderr %q has no protocolError", ta.stderr.String())
	}
}

func TestAnUnreadableRecipientIsDeliveredWithAStoreError(t *testing.T) {
	ta := newTestAdapter(t)
	ta.names.l.recipient = func(context.Context, uuid.UUID) (*types.Recipient, error) { return nil, errors.New("locked") }
	if !ta.handle(directText(peerACI)) || ta.rec.count("deliver direct directMessage name= source=none label=") != 1 {
		t.Fatalf("calls %q", joined(ta.rec.list()))
	}
	if !strings.Contains(ta.stderr.String(), "storeError") {
		t.Fatalf("stderr %q has no storeError", ta.stderr.String())
	}
}
