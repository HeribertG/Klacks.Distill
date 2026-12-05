// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package guard

import (
	"fmt"
	"os"
	"path/filepath"
	"slices"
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
	for _, p := range ScannedRoots {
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
	AllowedFieldValues[key] = FieldValue{Type: "*go.mau.fi/whatsmeow/proto/waCompanionReg.DeviceProps_PlatformType"}
	t.Cleanup(func() { delete(AllowedFields, key); delete(AllowedFieldValues, key) })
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

// TestAnInterfaceConversionOfALibraryValueIsCaught was the known limit of the call guard (a call through an anonymous interface
// that the client satisfies); the conversion of the client to that interface is now the finding.
func TestAnInterfaceConversionOfALibraryValueIsCaught(t *testing.T) {
	var got []string
	for _, f := range Findings(t, "testdata/bad", ".") {
		if strings.HasPrefix(f, "limit.go:") {
			got = append(got, f)
		}
	}
	want := []string{"limit.go:15: library value *go.mau.fi/whatsmeow.Client converted to interface{SendPresence(context.Context, go.mau.fi/whatsmeow/types.Presence) error}"}
	if !slices.Equal(got, want) {
		t.Fatalf("findings in limit.go\n%s\nwant\n%s", strings.Join(got, "\n"), strings.Join(want, "\n"))
	}
}

// TestNoReplaceOfALibraryModule refuses every replace directive (decision 1: no fork, also not of grpc, coder/websocket or any other
// dependency) except the Signal helper's replace of the own module by the parent directory; the guards' sample modules need none.
func TestNoReplaceOfALibraryModule(t *testing.T) {
	ownReplace := map[string]bool{filepath.Join("..", "sm", "go.mod"): true}
	for _, path := range []string{
		filepath.Join("..", "go.mod"), filepath.Join("..", "sm", "go.mod"),
		filepath.Join("testdata", "bad", "go.mod"), filepath.Join("..", "sm", "guard", "testdata", "bad", "go.mod"),
	} {
		raw, err := os.ReadFile(path)
		if err != nil {
			t.Fatal(err)
		}
		for _, f := range replaceFindings(t, path, raw, ownReplace[path]) {
			t.Error(f)
		}
	}
}

func TestEveryForeignReplaceIsRefused(t *testing.T) {
	raw := []byte("module x\n\nreplace (\n\t" + ownModule + " => ../\n\tgoogle.golang.org/grpc => ../grpc\n\t" +
		"github.com/coder/websocket v1.8.15 => example.invalid/websocket v1.8.15\n)\n")
	if got := replaceFindings(t, "go.mod", raw, true); len(got) != 2 {
		t.Fatalf("grpc and coder/websocket must be refused, the own module kept: %v", got)
	}
	if got := replaceFindings(t, "go.mod", raw, false); len(got) != 3 {
		t.Fatalf("outside sm/go.mod the own replace is refused too: %v", got)
	}
}

func replaceFindings(t *testing.T, path string, raw []byte, ownAllowed bool) []string {
	t.Helper()
	mf, err := modfile.Parse(path, raw, nil)
	if err != nil {
		t.Fatal(err)
	}
	var out []string
	for _, r := range mf.Replace {
		own := r.Old.Path == ownModule && r.Old.Version == "" && r.New.Path == "../" && r.New.Version == ""
		if !own || !ownAllowed {
			out = append(out, fmt.Sprintf("%s replaces %s %s => %s %s (decision 1: no fork)", path, r.Old.Path, r.Old.Version, r.New.Path, r.New.Version))
		}
	}
	return out
}

// TestEveryBypassIsCaught holds the ways around the first version of the guard that a review found (interface calls, field writes
// through parentheses, range clauses, increments, shadowed values, whole values, copies of a package variable, calls and copies
// through a library instance field, a write through one into a data field): each line of the sample is exactly one finding, and the
// plain reads (an event field, a string field, a comparison, len, a data method, an event type switch) are none.
func TestEveryBypassIsCaught(t *testing.T) {
	const wa = "go.mau.fi/whatsmeow"
	got := Findings(t, "testdata/bad", "./bypass")
	want := []string{
		"bypass/bypass.go:28: field " + wa + ".Client.EnableAutoReconnect",
		"bypass/bypass.go:29: field " + wa + ".Client.EnableAutoReconnect",
		"bypass/bypass.go:32: field " + wa + ".Client.EnableAutoReconnect",
		"bypass/bypass.go:34: field " + wa + ".Client.UnifiedSessionInterval",
		"bypass/bypass.go:35: field " + wa + ".Client.UnifiedSessionInterval",
		"bypass/bypass.go:36: field " + wa + ".KeepAliveIntervalMin",
		"bypass/bypass.go:37: address of field " + wa + ".Client.EnableAutoReconnect",
		"bypass/bypass.go:38: field " + wa + "/store.DeviceProps",
		"bypass/bypass.go:40: field a whole " + wa + ".Client value",
		"bypass/bypass.go:41: copy of library package variable " + wa + "/store.DeviceProps",
		"bypass/bypass.go:43: method GetOs on library package variable " + wa + "/store.DeviceProps",
		"bypass/bypass.go:44: copy of library package variable " + wa + "/store.DeviceProps.HistorySyncConfig",
		"bypass/bypass.go:49: library value *" + wa + ".Client converted to bad/bypass.presence",
		"bypass/bypass.go:52: type assertion to interface bad/bypass.presence",
		"bypass/bypass.go:53: library type *" + wa + ".Client as type argument of generic",
		"bypass/bypass.go:57: method Set on library field " + wa + ".Client.WebSocketHeaders",
		"bypass/bypass.go:58: copy of library field " + wa + ".Client.WebSocketHeaders",
		"bypass/bypass.go:60: copy of a whole " + wa + ".Client value",
		"bypass/bypass.go:62: field " + wa + ".Client.WebSocketHeaders[]",
		"bypass/bypass.go:63: method Set on library field " + wa + ".Client.WebSocketHeaders",
		"bypass/bypass.go:81: field " + wa + "/store.Device.ID.User",
	}
	if !slices.Equal(got, want) {
		t.Fatalf("findings\n%s\nwant exactly\n%s", strings.Join(got, "\n"), strings.Join(want, "\n"))
	}
}

func TestTheInterfaceTestSeesAConstraintAndTheClosure(t *testing.T) {
	joined := strings.Join(interfaceFindings(t, "testdata/bad", []string{"./bypass"}, map[string]bool{"bad/bypass.presence": true}), "\n")
	for _, want := range []string{
		"anonymous interface at bypass/bypass.go:21",
		"bad/bypass.presence is satisfied by go.mau.fi/whatsmeow.Client",
	} {
		if !strings.Contains(joined, want) {
			t.Errorf("missing finding %q in:\n%s", want, joined)
		}
	}
}

func TestEveryAllowedFieldHasAValueRule(t *testing.T) {
	for field := range AllowedFields {
		if _, ok := AllowedFieldValues[field]; !ok {
			t.Errorf("AllowedFields entry %s has no AllowedFieldValues rule", field)
		}
	}
	for field := range AllowedFieldValues {
		if _, ok := AllowedFields[field]; !ok {
			t.Errorf("AllowedFieldValues rule %s has no AllowedFields entry", field)
		}
	}
}

func TestTheLoadIgnoresFlagsThatChangeWhatIsScanned(t *testing.T) {
	t.Setenv("GOFLAGS", "-tags=evil -modfile=other.mod -mod=mod -overlay=o.json -buildvcs=false")
	var flags, work string
	for _, kv := range env(Options{}, AllTargets[0]) {
		if v, ok := strings.CutPrefix(kv, "GOFLAGS="); ok {
			flags = v
		}
		if v, ok := strings.CutPrefix(kv, "GOWORK="); ok {
			work = v
		}
	}
	if flags != "-mod=readonly -buildvcs=false" || work != "off" {
		t.Fatalf("GOFLAGS=%q GOWORK=%q, want only -mod=readonly -buildvcs=false and off", flags, work)
	}
}
