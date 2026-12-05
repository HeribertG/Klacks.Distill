// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package guard

import (
	"os"
	"path/filepath"
	"strconv"
	"strings"
	"testing"

	"golang.org/x/mod/modfile"
)

// Findings scans the helper packages matched by patterns (relative to dir) for all four targets without cgo and fails the test on a
// load error.
func Findings(t *testing.T, dir string, patterns ...string) []string {
	t.Helper()
	out, err := Scan(dir, Options{Targets: AllTargets}, patterns...)
	if err != nil {
		t.Fatal(err)
	}
	return out
}

func TestDataPackagesCannotReachTheNetwork(t *testing.T) {
	findings, excused, err := DataClosureFindings("..", Options{Targets: AllTargets}, WhatsAppDataPackages)
	if err != nil {
		t.Fatal(err)
	}
	for _, f := range findings {
		t.Error(f)
	}
	for importer := range TypeOnlyNetImporters {
		if !excused[importer] {
			t.Errorf("TypeOnlyNetImporters lists %s, which no longer imports net: remove the entry", importer)
		}
	}
}

func TestTheHelpersCallOnlyAllowListedFunctions(t *testing.T) {
	var patterns []string
	for _, p := range []string{"core", "wa", "cmd"} {
		if _, err := os.Stat(filepath.Join("..", p)); err == nil {
			patterns = append(patterns, "./"+p+"/...")
		}
	}
	if f := Findings(t, "..", patterns...); len(f) > 0 {
		t.Fatalf("guard findings:\n%s", strings.Join(f, "\n"))
	}
}

const samplePackage = "bad/good"

func usePlaces(t *testing.T, pkg, receiver string) {
	t.Helper()
	oldUnlink, oldLink, oldForget := UnlinkOnlyIn, LinkOnlyIn, ForgetOnlyIn
	prefix := pkg + "." + receiver + "."
	UnlinkOnlyIn = map[string]bool{prefix + "unlinkDevice": true}
	LinkOnlyIn = map[string]bool{prefix + "linkDevice": true}
	ForgetOnlyIn = map[string]bool{prefix + "forgetDevice": true}
	t.Cleanup(func() { UnlinkOnlyIn, LinkOnlyIn, ForgetOnlyIn = oldUnlink, oldLink, oldForget })
}

func TestTheGuardCatchesTheBadSample(t *testing.T) {
	usePlaces(t, samplePackage, "Adapter")
	joined := strings.Join(Findings(t, "testdata/bad", "."), "\n")
	for _, want := range []string{
		"not allow-listed go.mau.fi/whatsmeow.Client.SendMessage",
		"not allow-listed go.mau.fi/whatsmeow.Client.MarkRead",
		"not allow-listed go.mau.fi/whatsmeow.Client.SendPresence",
		"not allow-listed go.mau.fi/whatsmeow.Client.ConnectContext",
		"not allow-listed go.mau.fi/whatsmeow.Client.SubscribePresence",
		"not allow-listed go.mau.fi/whatsmeow.Client.SetForceActiveDeliveryReceipts",
		"not allow-listed go.mau.fi/whatsmeow/store.ContactStore.PutPushName",
		"go.mau.fi/whatsmeow.Client.Logout outside bad/good.Adapter.unlinkDevice",
		"go.mau.fi/whatsmeow.Client.GetQRChannel outside bad/good.Adapter.linkDevice",
		"go.mau.fi/whatsmeow/store.Device.Delete outside bad/good.Adapter.forgetDevice",
		"field go.mau.fi/whatsmeow.Client.SynchronousAck",
		"field go.mau.fi/whatsmeow.Client.EnableAutoReconnect",
		"address of field go.mau.fi/whatsmeow.Client.EnableDecryptedEventBuffer",
		"field go.mau.fi/whatsmeow/store.DeviceProps",
		"not allow-listed go.mau.fi/whatsmeow/util/log.Stdout",
		"field go.mau.fi/whatsmeow/store.DeviceProps.RequireFullSync",
		"field go.mau.fi/whatsmeow/store.DeviceProps.HistorySyncConfig.StorageQuotaMb",
		"address of field go.mau.fi/whatsmeow/store.DeviceProps.Os",
		"field go.mau.fi/whatsmeow.KeepAliveIntervalMin",
		"address of field go.mau.fi/whatsmeow.RequestFromPhoneDelay",
		"import \"unsafe\"",
		"os.WriteFile",
		"dot import of go.mau.fi/whatsmeow",
	} {
		if !strings.Contains(joined, want) {
			t.Errorf("missing finding %q in:\n%s", want, joined)
		}
	}
}

func TestTheGuardAcceptsTheAllowedUses(t *testing.T) {
	usePlaces(t, samplePackage, "Adapter")
	if f := Findings(t, "testdata/bad", "./good"); len(f) > 0 {
		t.Fatalf("the allowed uses were refused:\n%s", strings.Join(f, "\n"))
	}
}

func TestAPlaceIsPackageAndReceiverNotJustAName(t *testing.T) {
	freeFunctions := []int{13, 15, 17}
	allowedReceiver := []int{21, 23, 25}
	otherReceiver := []int{29, 31, 33}
	cases := []struct {
		name, pkg     string
		refused, kept []int
	}{
		{"same names in another package", samplePackage, append(append(append([]int{}, freeFunctions...), allowedReceiver...), otherReceiver...), nil},
		{"same package: only the allowed receiver type passes", "bad/impostor", append(append([]int{}, freeFunctions...), otherReceiver...), allowedReceiver},
	}
	for _, c := range cases {
		usePlaces(t, c.pkg, "Adapter")
		got := map[int]bool{}
		for _, line := range Findings(t, "testdata/bad", "./impostor") {
			parts := strings.SplitN(line, ":", 3)
			n, err := strconv.Atoi(parts[1])
			if err != nil {
				t.Fatalf("finding without a line: %s", line)
			}
			got[n] = true
		}
		for _, n := range c.refused {
			if !got[n] {
				t.Errorf("%s: line %d must be refused", c.name, n)
			}
		}
		for _, n := range c.kept {
			if got[n] {
				t.Errorf("%s: line %d is the allowed place and must pass", c.name, n)
			}
		}
	}
}

func TestAFieldOfALibraryPackageVariableNeedsItsExactEntry(t *testing.T) {
	const key = "go.mau.fi/whatsmeow/store.DeviceProps.PlatformType"
	const value = "waCompanionReg.DeviceProps_CHROME.Enum()"
	if f := Findings(t, "testdata/bad", "./chain"); len(f) != 1 || !strings.Contains(f[0], "field "+key) {
		t.Fatalf("without an entry: %v", f)
	}
	AllowedFields[key] = "waCompanionReg.DeviceProps_FIREFOX.Enum()"
	t.Cleanup(func() { delete(AllowedFields, key) })
	if f := Findings(t, "testdata/bad", "./chain"); len(f) != 1 {
		t.Fatalf("with another value: %v", f)
	}
	AllowedFields[key] = value
	if f := Findings(t, "testdata/bad", "./chain"); len(f) != 0 {
		t.Fatalf("with the exact value: %v", f)
	}
}

func TestTheDeviceNameEntryAcceptsOnlyItsExactValue(t *testing.T) {
	const key = "go.mau.fi/whatsmeow/store.DeviceProps.Os"
	if AllowedFields[key] != "&name" {
		t.Fatalf("the device name is set from the start line's name only, as &name: %q", AllowedFields[key])
	}
	f := Findings(t, "testdata/bad", "./devname")
	if len(f) != 1 || !strings.Contains(f[0], "field "+key) || !strings.Contains(f[0], "devname.go:13") {
		t.Fatalf("only the second assignment (another value text) must be refused: %v", f)
	}
	for _, other := range []string{"PlatformType", "RequireFullSync", "Version", "HistorySyncConfig"} {
		if _, ok := AllowedFields["go.mau.fi/whatsmeow/store.DeviceProps."+other]; ok {
			t.Errorf("DeviceProps.%s is not needed for the device name and stays refused", other)
		}
	}
}

func TestKnownLimitInterfaceConversionIsNotCaught(t *testing.T) {
	for _, f := range Findings(t, "testdata/bad", ".") {
		if strings.HasPrefix(f, "limit.go:") {
			t.Fatalf("the documented limit no longer holds, update the package doc and the README: %s", f)
		}
	}
}

func TestNoReplaceOfALibraryModule(t *testing.T) {
	for _, path := range []string{filepath.Join("..", "go.mod"), filepath.Join("..", "sm", "go.mod")} {
		raw, err := os.ReadFile(path)
		if os.IsNotExist(err) {
			continue
		}
		mf, err := modfile.Parse(path, raw, nil)
		if err != nil {
			t.Fatal(err)
		}
		for _, r := range mf.Replace {
			if strings.HasPrefix(r.Old.Path, "go.mau.fi/") || strings.HasPrefix(r.Old.Path, "maunium.net/") {
				t.Errorf("%s replaces %s (decision 1: no fork)", path, r.Old.Path)
			}
		}
	}
	if _, err := os.Stat(filepath.Join("..", "vendor")); err == nil {
		t.Error("a vendor folder is a fork by another name")
	}
}
