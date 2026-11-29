// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package guard

import (
	"strings"
	"testing"
)

func TestRefusedFunctionsAreNotAllowListed(t *testing.T) {
	for _, name := range []string{
		"SendMessage", "SendPeerMessage", "MarkRead", "SendPresence", "SendChatPresence", "SubscribePresence",
		"SendAppState", "RejectCall", "SetForceActiveDeliveryReceipts", "SendMediaRetryReceipt",
		"RegisterForPushNotifications", "JoinGroupWithLink", "LeaveGroup", "UpdateGroupParticipants", "SetGroupName",
		"FollowNewsletter", "Download", "DownloadAny", "SendFBMessage", "BuildRevoke", "ConnectContext",
	} {
		if _, ok := Allowed["go.mau.fi/whatsmeow.Client."+name]; ok {
			t.Errorf("%s must never be allow-listed", name)
		}
	}
	for _, name := range []string{
		"ContactStore.PutPushName", "ContactStore.PutBusinessName", "ContactStore.PutContactName", "ContactStore.PutAllContactNames",
		"LIDStore.PutLIDMapping", "LIDStore.PutManyLIDMappings", "Device.Save",
	} {
		if _, ok := Allowed["go.mau.fi/whatsmeow/store."+name]; ok {
			t.Errorf("store.%s writes to the store and must never be allow-listed", name)
		}
	}
	if Allowed["go.mau.fi/whatsmeow/store.Device.Delete"] != PurposeForget || ForgetOnlyIn != "forgetDevice" {
		t.Error("Device.Delete (local device delete, no network) only for forget, and only inside forgetDevice")
	}
	if Allowed["go.mau.fi/whatsmeow.Client.PairPhone"] != PurposeLink || Allowed["go.mau.fi/whatsmeow.Client.Logout"] != PurposeUnlink {
		t.Error("PairPhone only for link, Logout only for unlink")
	}
	if Allowed["go.mau.fi/whatsmeow.Client.WaitForConnection"] != PurposeUnlink {
		t.Error("WaitForConnection only for unlink")
	}
}

func TestEveryAllowListedFunctionIsInsideALibrary(t *testing.T) {
	inside := func(name string) bool {
		for _, p := range LibraryPrefixes {
			if strings.HasPrefix(name, p+".") || strings.HasPrefix(name, p+"/") {
				return true
			}
		}
		return false
	}
	for name := range Allowed {
		if !inside(name) {
			t.Errorf("%s is outside every library prefix and could never match", name)
		}
	}
	for name := range AllowedFields {
		if !inside(name) {
			t.Errorf("%s is outside every library prefix and could never match", name)
		}
	}
}
