// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package adapter

import (
	"context"
	"errors"
	"testing"
	"time"

	"go.mau.fi/whatsmeow"
	"go.mau.fi/whatsmeow/proto/waCompanionReg"
	"go.mau.fi/whatsmeow/store"
	"go.mau.fi/whatsmeow/types"
	"google.golang.org/protobuf/proto"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/contract"
)

const deviceNameFromStart = "Klacks Distill (read-only)"

func TestTheDeviceNameFromTheStartLineIsTheOnlyDevicePropertyThatChanges(t *testing.T) {
	savedOS, savedType := store.DeviceProps.Os, store.DeviceProps.PlatformType
	savedVersion := proto.Clone(store.DeviceProps.Version)
	t.Cleanup(func() { store.DeviceProps.Os, store.DeviceProps.PlatformType = savedOS, savedType })
	setDeviceName(deviceNameFromStart)
	if store.DeviceProps.GetOs() != deviceNameFromStart {
		t.Fatalf("os %q", store.DeviceProps.GetOs())
	}
	if store.DeviceProps.GetPlatformType() != waCompanionReg.DeviceProps_UNKNOWN {
		t.Fatalf("the platform type stays the library default, got %v", store.DeviceProps.GetPlatformType())
	}
	if !proto.Equal(store.DeviceProps.Version, savedVersion) {
		t.Fatal("the version of the companion stays as it is")
	}
	setDeviceName("")
	if store.DeviceProps.GetOs() != deviceNameFromStart {
		t.Fatalf("an empty name must not wipe the name: %q", store.DeviceProps.GetOs())
	}
}

func TestOwnIDsAndNameAreReadFromTheStoreOfTheClient(t *testing.T) {
	linked := whatsmeow.Client{Store: &store.Device{ID: &types.JID{User: "99900000042", Device: 7, Server: types.DefaultUserServer}, LID: ownerLID, PushName: "Owner"}}
	got := ownIDs(&linked)
	if got.PN != ownerPN || got.LID != ownerLID {
		t.Fatalf("got %+v, the device part must be dropped", got)
	}
	if ownName(&linked) != "Owner" {
		t.Fatal("push name")
	}
	if ids := ownIDs(&whatsmeow.Client{Store: &store.Device{}}); !ids.PN.IsEmpty() || !ids.LID.IsEmpty() {
		t.Fatalf("an unlinked device has no ids: %+v", ids)
	}
}

func TestSelfKeyPrefersTheLIDAndCarriesOnlyTheLastTwoDigits(t *testing.T) {
	a := newTestAdapter(t, newRecorder(), &fakeDirectory{})
	self := a.makeSelf(ownerPN, ownerLID, "Owner")
	if self.PhoneLast2 != "42" || self.Name != "Owner" || !contract.ValidKey(self.Key) {
		t.Fatalf("%+v", self)
	}
	byPhone := a.makeSelf(ownerPN, types.JID{}, "Owner")
	if byPhone.Key == self.Key {
		t.Fatal("without a LID the key is built from the phone number user, which is another canonical id")
	}
	if a.makeSelf(types.JID{User: "7", Server: types.DefaultUserServer}, ownerLID, "").PhoneLast2 != "" {
		t.Fatal("a phone number shorter than two digits has no last two")
	}
}

type fakeLookups struct {
	contacts map[types.JID]types.ContactInfo
	pnOfLID  map[types.JID]types.JID
	lidOfPN  map[types.JID]types.JID
	groups   map[types.JID]string
	groupErr error
	reads    []types.JID
	deadline bool
}

func (f *fakeLookups) lookups(now func() time.Time) lookups {
	return lookups{
		contact: func(_ context.Context, j types.JID) (types.ContactInfo, error) {
			c, ok := f.contacts[j]
			c.Found = ok
			return c, nil
		},
		pnForLID: func(_ context.Context, j types.JID) (types.JID, error) { return f.pnOfLID[j], nil },
		lidForPN: func(_ context.Context, j types.JID) (types.JID, error) { return f.lidOfPN[j], nil },
		group: func(ctx context.Context, j types.JID) (string, error) {
			_, f.deadline = ctx.Deadline()
			f.reads = append(f.reads, j)
			return f.groups[j], f.groupErr
		},
		now: now,
	}
}

func TestContactNamesComeFromTheContactStoreWithTheLIDMappedBack(t *testing.T) {
	lidAnna := types.NewJID("222222222222222", types.HiddenUserServer)
	f := &fakeLookups{
		contacts: map[types.JID]types.ContactInfo{
			annaJID: {FullName: "Anna Muster", FirstName: "Anna", BusinessName: "Muster AG"},
			types.NewJID("999000000002", types.DefaultUserServer): {FirstName: "Beat"},
		},
		pnOfLID: map[types.JID]types.JID{lidAnna: annaJID},
	}
	d := newDirectory(context.Background(), f.lookups(time.Now))
	cases := []struct {
		name     string
		jid      types.JID
		contact  string
		business string
	}{
		{"full name and business name", annaJID, "Anna Muster", "Muster AG"},
		{"first name when there is no full name", types.NewJID("999000000002", types.DefaultUserServer), "Beat", ""},
		{"a LID sender is mapped to the phone number the contact store knows", lidAnna, "Anna Muster", "Muster AG"},
		{"nobody known", types.NewJID("999000000003", types.DefaultUserServer), "", ""},
	}
	for _, tc := range cases {
		t.Run(tc.name, func(t *testing.T) {
			contact, business := d.ContactName(context.Background(), tc.jid)
			if contact != tc.contact || business != tc.business {
				t.Fatalf("got %q, %q", contact, business)
			}
		})
	}
}

func TestCanonicalIdsPreferTheLIDAndFallBackToTheUser(t *testing.T) {
	lid := types.NewJID("222222222222222", types.HiddenUserServer)
	f := &fakeLookups{lidOfPN: map[types.JID]types.JID{annaJID: lid}}
	d := newDirectory(context.Background(), f.lookups(time.Now))
	for _, tc := range []struct {
		name string
		jid  types.JID
		want string
	}{
		{"a phone number with a known LID", types.JID{User: annaJID.User, Device: 3, Server: annaJID.Server}, lid.User},
		{"a phone number without one", types.NewJID("999000000009", types.DefaultUserServer), "999000000009"},
		{"a LID", lid, lid.User},
		{"a group", groupJID, groupJID.User},
	} {
		if got := d.Canonical(tc.jid); got != tc.want {
			t.Errorf("%s: got %q, want %q", tc.name, got, tc.want)
		}
	}
}

func TestAGroupLabelIsReadOncePerDayAndTheReadIsBounded(t *testing.T) {
	now := clockNow
	f := &fakeLookups{groups: map[types.JID]string{groupJID: "Familie"}}
	d := newDirectory(context.Background(), f.lookups(func() time.Time { return now }))
	if got := d.GroupName(context.Background(), groupJID); got != "Familie" {
		t.Fatalf("got %q", got)
	}
	if !f.deadline {
		t.Fatal("a group read without a deadline can eat the whole drain window")
	}
	now = now.Add(groupLabelTTL - time.Minute)
	d.GroupName(context.Background(), groupJID)
	if len(f.reads) != 1 {
		t.Fatalf("a second read within 24 hours: %d reads", len(f.reads))
	}
	now = now.Add(2 * time.Minute)
	d.GroupName(context.Background(), groupJID)
	if len(f.reads) != 2 {
		t.Fatalf("after 24 hours the label is read again: %d reads", len(f.reads))
	}
}

func TestAFailedGroupReadIsRetriedLaterNotOnEveryMessage(t *testing.T) {
	now := clockNow
	f := &fakeLookups{groupErr: errors.New("timeout")}
	d := newDirectory(context.Background(), f.lookups(func() time.Time { return now }))
	for range 5 {
		if got := d.GroupName(context.Background(), groupJID); got != "" {
			t.Fatalf("a failed read has no label: %q", got)
		}
	}
	if len(f.reads) != 1 {
		t.Fatalf("every message of a group asked WhatsApp again: %d reads", len(f.reads))
	}
	now = now.Add(groupFailureRetry + time.Second)
	d.GroupName(context.Background(), groupJID)
	if len(f.reads) != 2 {
		t.Fatalf("the read must be retried after the retry interval: %d reads", len(f.reads))
	}
}
