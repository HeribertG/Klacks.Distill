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
	if Allowed["go.mau.fi/whatsmeow/store.Device.Delete"] != PurposeForget || !onlyAdapters(ForgetOnlyIn, "forgetDevice") {
		t.Error("Device.Delete (local device delete, no network) only for forget, and only inside the adapter's forgetDevice")
	}
	if !onlyAdapters(UnlinkOnlyIn, "unlinkDevice") || !onlyAdapters(LinkOnlyIn, "linkDevice") {
		t.Error("unlink and link functions only inside the adapter's unlinkDevice and linkDevice (package and receiver count)")
	}
	if Allowed["go.mau.fi/whatsmeow.Client.PairPhone"] != PurposeLink || Allowed["go.mau.fi/whatsmeow.Client.Logout"] != PurposeUnlink {
		t.Error("PairPhone only for link, Logout only for unlink")
	}
	if Allowed["go.mau.fi/whatsmeow.Client.WaitForConnection"] != PurposeUnlink {
		t.Error("WaitForConnection only for unlink")
	}
}

// onlyAdapters tells whether places holds exactly the named method of the WhatsApp and of the Signal adapter.
func onlyAdapters(places map[string]bool, method string) bool {
	return len(places) == 2 && places[adapterType+"."+method] && places[signalAdapterType+"."+method]
}

func TestRefusedSignalFunctionsAreNotAllowListed(t *testing.T) {
	if len(RefusedSignal) == 0 {
		t.Fatal("the list of refused Signal functions is empty")
	}
	seen := map[string]bool{}
	for _, name := range RefusedSignal {
		if seen[name] {
			t.Errorf("%s is listed twice", name)
		}
		seen[name] = true
		if _, ok := Allowed[name]; ok {
			t.Errorf("%s must never be allow-listed", name)
		}
		if !isLibrary(name) {
			t.Errorf("%s is outside every library prefix", name)
		}
	}
	const sm = "go.mau.fi/mautrix-signal/pkg/signalmeow"
	if Allowed[sm+".PerformProvisioning"] != PurposeLink || Allowed[sm+".Client.Unlink"] != PurposeUnlink {
		t.Error("PerformProvisioning only for link, Unlink only for unlink")
	}
	if Allowed[sm+".Client.ClearKeysAndDisconnect"] != PurposeForget || Allowed[sm+"/store.Container.DeleteDevice"] != PurposeForget {
		t.Error("ClearKeysAndDisconnect and DeleteDevice (local only) only for forget")
	}
	for field, value := range map[string]string{
		sm + ".Client.SyncContactsOnConnect":         "false",
		sm + "/store.Device.EventBuffer":             "buffer",
		sm + "/web.SignalHTTPClient.Transport":       "filter",
		sm + "/web.SignalUploadHTTPClient.Transport": "filter",

		sm + "/store.BufferedEvent.Plaintext":       "event.Plaintext",
		sm + "/store.BufferedEvent.ServerTimestamp": "event.ServerTimestamp",
		sm + "/store.BufferedEvent.InsertTimestamp": "event.Inserted.UnixMilli()",
	} {
		if AllowedFields[field] != value {
			t.Errorf("%s may be set to %q only, the entry says %q", field, value, AllowedFields[field])
		}
	}
	for field, rule := range map[string]FieldValue{
		sm + ".Client.SyncContactsOnConnect":         {Type: "bool", Constant: "false"},
		sm + "/store.Device.EventBuffer":             {Type: "*" + ownModule + "/sm/adapter.eventBuffer"},
		sm + "/web.SignalHTTPClient.Transport":       {Type: "*" + ownModule + "/sm/netfilter.Filter"},
		sm + "/web.SignalUploadHTTPClient.Transport": {Type: "*" + ownModule + "/sm/netfilter.Filter"},

		sm + "/store.BufferedEvent.Plaintext":       {Type: "[]byte"},
		sm + "/store.BufferedEvent.ServerTimestamp": {Type: "uint64"},
		sm + "/store.BufferedEvent.InsertTimestamp": {Type: "int64"},
	} {
		if AllowedFieldValues[field] != rule {
			t.Errorf("%s must hold %+v only, the rule says %+v", field, rule, AllowedFieldValues[field])
		}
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
