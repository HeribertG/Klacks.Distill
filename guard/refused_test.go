// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package guard

import (
	"os"
	"path/filepath"
	"strings"
	"testing"

	"golang.org/x/mod/modfile"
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
	if Allowed["go.mau.fi/whatsmeow/store.Device.Delete"] != PurposeForget || ForgetOnlyIn != adapterType+".forgetDevice" {
		t.Error("Device.Delete (local device delete, no network) only for forget, and only inside the adapter's forgetDevice")
	}
	if UnlinkOnlyIn != adapterType+".unlinkDevice" || LinkOnlyIn != adapterType+".linkDevice" {
		t.Error("unlink and link functions only inside the adapter's unlinkDevice and linkDevice (package and receiver count)")
	}
	if Allowed["go.mau.fi/whatsmeow.Client.PairPhone"] != PurposeLink || Allowed["go.mau.fi/whatsmeow.Client.Logout"] != PurposeUnlink {
		t.Error("PairPhone only for link, Logout only for unlink")
	}
	if Allowed["go.mau.fi/whatsmeow.Client.WaitForConnection"] != PurposeUnlink {
		t.Error("WaitForConnection only for unlink")
	}
}

func TestEveryMauModuleOfGoModIsALibraryPrefix(t *testing.T) {
	raw, err := os.ReadFile(filepath.Join("..", "go.mod"))
	if err != nil {
		t.Fatal(err)
	}
	mf, err := modfile.Parse("go.mod", raw, nil)
	if err != nil {
		t.Fatal(err)
	}
	found := 0
	for _, r := range mf.Require {
		if !strings.HasPrefix(r.Mod.Path, "go.mau.fi/") && !strings.HasPrefix(r.Mod.Path, "maunium.net/") {
			continue
		}
		found++
		if !isLibrary(r.Mod.Path) {
			t.Errorf("%s is a module of the same maintainers as the library but no LibraryPrefixes entry covers it: its functions would be unchecked", r.Mod.Path)
		}
	}
	if found == 0 {
		t.Fatal("no go.mau.fi module in go.mod: the test reads the wrong file")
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
