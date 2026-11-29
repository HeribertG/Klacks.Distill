// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package adapter

import (
	"context"
	"fmt"
	"slices"
	"testing"
	"time"

	"go.mau.fi/whatsmeow/types/events"

	"github.com/HeribertG/Klacks.Distill.Helpers/core/contract"
)

const (
	banDuration = 24 * time.Hour
	annaName    = "Anna Muster"
)

func TestHandle(t *testing.T) {
	cases := []struct {
		name       string
		event      any
		deliver    bool
		want       []string
		wantReturn bool
		wantDir    []string
	}{
		{
			name: "a direct message is delivered and the ack follows the answer", event: directText("3EB0A1", "Hallo"), deliver: true,
			want:       []string{"traffic", "deliver directMessage kind=text name=" + annaName + " viewOnce=false preview=Hallo"},
			wantReturn: true, wantDir: []string{"contactName"},
		},
		{
			name: "a nack makes the library send no receipt", event: directText("3EB0A1", "Hallo"), deliver: false,
			want:       []string{"traffic", "deliver directMessage kind=text name=" + annaName + " viewOnce=false preview=Hallo"},
			wantReturn: false, wantDir: []string{"contactName"},
		},
		{
			name: "group chatter is dropped without any group read", event: groupChatter("3EB0A2"), deliver: false,
			want: []string{"traffic"}, wantReturn: true,
		},
		{
			name: "a mention in a group is delivered with the label read once", event: groupMention("3EB0A3"), deliver: true,
			want:       []string{"traffic", "deliver mention kind=text name=" + annaName + " viewOnce=false preview=@owner"},
			wantReturn: true, wantDir: []string{"contactName", "groupName"},
		},
		{
			name: "a revoke in a direct chat", event: revoke(directInfo("3EB0A4"), "3EB0A1"), deliver: true,
			want: []string{"traffic", "revoked direct=true"}, wantReturn: true,
		},
		{
			name: "a message of the owner's own is dropped", event: func() *events.Message {
				m := directText("3EB0A5", "x")
				m.Info.IsFromMe = true
				return m
			}(), deliver: true,
			want: []string{"traffic"}, wantReturn: true,
		},
		{name: "the offline queue is complete", event: &events.OfflineSyncCompleted{Count: 3}, want: []string{"traffic", "queueComplete"}, wantReturn: true},
		{name: "connected", event: &events.Connected{}, want: []string{"traffic", "state connected"}, wantReturn: true},
		{name: "a disconnect is not server traffic", event: &events.Disconnected{}, want: []string{"state idle"}, wantReturn: true},
		{name: "logged out", event: &events.LoggedOut{}, want: []string{"traffic", "terminal loggedOut"}, wantReturn: true},
		{name: "keys in use", event: &events.StreamReplaced{}, want: []string{"traffic", "terminal keysInUse"}, wantReturn: true},
		{name: "client outdated", event: &events.ClientOutdated{}, want: []string{"traffic", "terminal outdated"}, wantReturn: true},
		{name: "temporary ban", event: &events.TemporaryBan{Expire: banDuration}, want: []string{"traffic", "terminal tempBanned +24h0m0s"}, wantReturn: true},
		{
			name:    "an undecryptable view-once message in a direct chat is noted without text",
			event:   &events.UndecryptableMessage{Info: directInfo("3EB0A6"), IsUnavailable: true, UnavailableType: events.UnavailableTypeViewOnce},
			want:    []string{"traffic", "deliver directMessage kind=other name=" + annaName + " viewOnce=true preview="},
			deliver: true, wantReturn: true, wantDir: []string{"contactName"},
		},
		{
			name:  "an undecryptable view-once message in a group is dropped",
			event: &events.UndecryptableMessage{Info: groupInfo("3EB0A7"), IsUnavailable: true, UnavailableType: events.UnavailableTypeViewOnce},
			want:  []string{"traffic"}, wantReturn: true,
		},
		{
			name:  "any other undecryptable message is dropped",
			event: &events.UndecryptableMessage{Info: directInfo("3EB0A8"), UnavailableType: events.UnavailableTypeSenderDrop},
			want:  []string{"traffic"}, wantReturn: true,
		},
		{name: "an event of no interest only counts as traffic", event: &events.KeepAliveRestored{}, want: []string{"traffic"}, wantReturn: true},
	}
	for _, tc := range cases {
		t.Run(tc.name, func(t *testing.T) {
			rec := newRecorder()
			rec.deliverResult = tc.deliver
			dir := &fakeDirectory{contactName: annaName, groupLabel: "Familie"}
			a := newTestAdapter(t, rec, dir)
			if got := a.handle(tc.event); got != tc.wantReturn {
				t.Fatalf("handle returned %v, want %v", got, tc.wantReturn)
			}
			if got := rec.list(); !slices.Equal(got, tc.want) {
				t.Fatalf("calls %v, want %v", got, tc.want)
			}
			if got := dir.list(); !slices.Equal(got, tc.wantDir) {
				t.Fatalf("directory reads %v, want %v", got, tc.wantDir)
			}
		})
	}
}

func TestAPhoneLikeContactNameIsNeverDelivered(t *testing.T) {
	rec := newRecorder()
	a := newTestAdapter(t, rec, &fakeDirectory{contactName: "+999 000 000 001"})
	a.handle(directText("3EB0B1", "x"))
	if got := rec.lastMessage.Sender.Name; got != "Anna" {
		t.Fatalf("the contact name looks like a phone number, the push name is the next choice: %q", got)
	}
}

func TestAPanicInTheHandlerIsContainedAndTheMessageIsDroppedNotRedelivered(t *testing.T) {
	rec := newRecorder()
	a := newTestAdapter(t, rec, &fakeDirectory{panics: true})
	if !a.handle(directText("3EB0C1", "x")) {
		t.Fatal("a handler that panics would make the library acknowledge a message that was never delivered; the adapter drops it and answers true (P9)")
	}
	if slices.ContainsFunc(rec.list(), func(c string) bool { return len(c) >= 7 && c[:7] == "deliver" }) {
		t.Fatalf("nothing may be delivered: %v", rec.list())
	}
}

func TestMessagesFromTheLibrarysUnserialisedHandlerReachTheEngineOneAtATimeAndInOrder(t *testing.T) {
	const messages = 6
	rec := newRecorder()
	release := make(chan struct{})
	rec.onDeliver = func(context.Context, contract.Message) { <-release }
	a := newTestAdapter(t, rec, &fakeDirectory{contactName: annaName})
	done := make(chan struct{}, messages)
	var want []string
	for i := range messages {
		id := fmt.Sprintf("3EB%02d", i)
		want = append(want, "deliver directMessage kind=text name="+annaName+" viewOnce=false preview="+id)
		go func() {
			a.handle(directText(id, id))
			done <- struct{}{}
		}()
		if i == 0 {
			waitFor(t, func() bool { return slices.Contains(rec.list(), want[0]) })
		} else {
			waitFor(t, func() bool { return a.msgs.Waiting() == i })
		}
	}
	for range messages {
		release <- struct{}{}
		<-done
	}
	var got []string
	for _, c := range rec.list() {
		if c != "traffic" {
			got = append(got, c)
		}
	}
	if !slices.Equal(got, want) {
		t.Fatalf("deliveries %v, want the order the events arrived: %v", got, want)
	}
	if rec.peak != 1 {
		t.Fatalf("%d deliveries were in flight at once", rec.peak)
	}
}

func TestADeliveryContextOutlivesEveryLinkAndConnectionOperation(t *testing.T) {
	rec := newRecorder()
	a := newTestAdapter(t, rec, &fakeDirectory{contactName: annaName})
	a.handle(directText("3EB0D1", "x"))
	a.CancelLink()
	a.Link(t.Context(), "qr", "")
	a.Disconnect()
	a.handle(directText("3EB0D2", "y"))
	if len(rec.ctxs) != 2 {
		t.Fatalf("deliveries %d", len(rec.ctxs))
	}
	for i, ctx := range rec.ctxs {
		if ctx.Err() != nil {
			t.Fatalf("the context of delivery %d ended before the adapter was closed: %v", i, ctx.Err())
		}
	}
	a.Close()
	if rec.ctxs[0].Err() == nil {
		t.Fatal("closing the adapter must release a delivery that is still waiting")
	}
}
