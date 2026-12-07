// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Package guard_test runs the call guard, the closed import list and the data package proof of the root guard over the Signal
// helper's packages, with cgo and for the runner's own platform only (the type check of libsignalgo needs a C compiler for the
// target, which each build runner has). The helper packages are found on disk: every directory of the sm module with non-test Go
// files, except this one, testdata and the build probe cmd/sm-probe (each excluded as that one directory, not as a subtree), so a
// new package is guarded from its first file on.
package guard_test

import (
	"io/fs"
	"os"
	"path/filepath"
	"runtime"
	"slices"
	"strings"
	"testing"

	"golang.org/x/mod/modfile"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/guard"
)

const sampleDir = "testdata/bad"

// excludedDirs are guard.SignalExcludedDirs relative to the sm module.
var excludedDirs = func() map[string]bool {
	out := map[string]bool{}
	for _, d := range guard.SignalExcludedDirs {
		out[strings.TrimPrefix(d, "sm/")] = true
	}
	return out
}()

func options() guard.Options {
	return guard.Options{CGO: true, Targets: []guard.Target{{GOOS: runtime.GOOS, GOARCH: runtime.GOARCH}}}
}

// helperPatterns returns "./dir" for every directory of the sm module (relative to "..") that holds a non-test Go file, the module
// root included as ".", except the excluded directories themselves and every testdata, "." or "_" directory (none may exist
// beside guard/testdata, the root guard checks that).
func helperPatterns(t *testing.T) []string {
	t.Helper()
	var out []string
	err := filepath.WalkDir("..", func(path string, d fs.DirEntry, err error) error {
		if err != nil {
			return err
		}
		rel, relErr := filepath.Rel("..", path)
		if relErr != nil {
			return relErr
		}
		rel = filepath.ToSlash(rel)
		if d.IsDir() {
			if rel != "." && (d.Name() == "testdata" || strings.HasPrefix(d.Name(), ".") || strings.HasPrefix(d.Name(), "_")) {
				return filepath.SkipDir
			}
			return nil
		}
		if !strings.HasSuffix(rel, ".go") || strings.HasSuffix(rel, "_test.go") || excludedDirs[filepath.ToSlash(filepath.Dir(rel))] {
			return nil
		}
		pattern := "./" + filepath.ToSlash(filepath.Dir(rel))
		if pattern == "./." {
			pattern = "."
		}
		if !slices.Contains(out, pattern) {
			out = append(out, pattern)
		}
		return nil
	})
	if err != nil {
		t.Fatal(err)
	}
	slices.Sort(out)
	return out
}

func scan(t *testing.T, dir string, patterns ...string) []string {
	t.Helper()
	findings, err := guard.Scan(dir, options(), patterns...)
	if err != nil {
		t.Fatal(err)
	}
	return findings
}

// usePlaces points the link, unlink and forget places at the sample's Adapter for the duration of the test.
func usePlaces(t *testing.T) {
	t.Helper()
	oldUnlink, oldLink, oldForget := guard.UnlinkOnlyIn, guard.LinkOnlyIn, guard.ForgetOnlyIn
	guard.UnlinkOnlyIn = map[string]bool{"bad/good.Adapter.unlinkDevice": true}
	guard.LinkOnlyIn = map[string]bool{"bad/good.Adapter.linkDevice": true}
	guard.ForgetOnlyIn = map[string]bool{"bad/good.Adapter.forgetDevice": true}
	t.Cleanup(func() { guard.UnlinkOnlyIn, guard.LinkOnlyIn, guard.ForgetOnlyIn = oldUnlink, oldLink, oldForget })
}

func TestTheSignalHelperCallsOnlyAllowListedFunctions(t *testing.T) {
	patterns := helperPatterns(t)
	if len(patterns) == 0 {
		t.Log("no Signal helper package yet; the samples below still prove the guard under cgo")
		return
	}
	for _, f := range scan(t, "..", patterns...) {
		t.Error(f)
	}
}

func TestTheSignalImportsAreAClosedList(t *testing.T) {
	patterns := helperPatterns(t)
	actual := map[string][]string{}
	if len(patterns) > 0 {
		var err error
		if actual, err = guard.Imports("..", options(), patterns...); err != nil {
			t.Fatal(err)
		}
	}
	if f := guard.ImportFindings("AllowedSignalImports", guard.AllowedSignalImports, actual); len(f) > 0 {
		t.Fatalf("imports differ from AllowedSignalImports in guard/imports.go (a new import needs a reviewed entry, a stale entry must go):\n%s", strings.Join(f, "\n"))
	}
}

func TestTheSignalGuardCatchesTheBadSample(t *testing.T) {
	const sm = "go.mau.fi/mautrix-signal/pkg/signalmeow"
	got := scan(t, sampleDir, ".")
	want := []string{
		"bad.go:14: not allow-listed " + sm + ".Client.SendMessage",
		"bad.go:15: not allow-listed " + sm + ".Client.LookupPhone",
		"bad.go:16: not allow-listed " + sm + ".Client.UpdateDeviceName",
		"bad.go:17: field " + sm + ".Client.SyncContactsOnConnect",
	}
	if !slices.Equal(got, want) {
		t.Fatalf("findings\n%s\nwant exactly\n%s", strings.Join(got, "\n"), strings.Join(want, "\n"))
	}
}

func TestEveryRefusedSignalFunctionIsCaught(t *testing.T) {
	joined := strings.Join(scan(t, sampleDir, "./refused"), "\n")
	for _, name := range guard.RefusedSignal {
		if !strings.Contains(joined, ": not allow-listed "+name+"\n") && !strings.HasSuffix(joined, ": not allow-listed "+name) {
			t.Errorf("%s is not caught:\n%s", name, joined)
		}
	}
}

// useSampleTypes points the type rules of the EventBuffer and Transport fields at the good sample's stand-ins.
func useSampleTypes(t *testing.T) {
	t.Helper()
	const sm = "go.mau.fi/mautrix-signal/pkg/signalmeow"
	sample := map[string]string{
		sm + "/store.Device.EventBuffer":             "*bad/good.memBuffer",
		sm + "/web.SignalHTTPClient.Transport":       "*bad/good.netFilter",
		sm + "/web.SignalUploadHTTPClient.Transport": "*bad/good.netFilter",
	}
	old := map[string]guard.FieldValue{}
	for field, typ := range sample {
		old[field] = guard.AllowedFieldValues[field]
		guard.AllowedFieldValues[field] = guard.FieldValue{Type: typ}
	}
	t.Cleanup(func() {
		for field, v := range old {
			guard.AllowedFieldValues[field] = v
		}
	})
}

func TestTheSignalGuardAcceptsTheAllowedUses(t *testing.T) {
	usePlaces(t)
	useSampleTypes(t)
	if f := scan(t, sampleDir, "./good"); len(f) > 0 {
		t.Fatalf("the allowed uses were refused:\n%s", strings.Join(f, "\n"))
	}
}

// TestEverySignalEntryMatchesARealUse removes the Signal entries and expects the good sample to name each of them: an entry with
// a wrong receiver or package would match nothing and protect nothing.
func TestEverySignalEntryMatchesARealUse(t *testing.T) {
	usePlaces(t)
	var names, fields []string
	for name := range guard.Allowed {
		if isSignal(name) {
			names = append(names, name)
		}
	}
	for field := range guard.AllowedFields {
		if isSignal(field) {
			fields = append(fields, field)
		}
	}
	if len(names) == 0 || len(fields) == 0 {
		t.Fatal("no Signal entry in Allowed or AllowedFields")
	}
	removed := map[string]guard.Purpose{}
	removedFields := map[string]string{}
	for _, n := range names {
		removed[n] = guard.Allowed[n]
		delete(guard.Allowed, n)
	}
	for _, f := range fields {
		removedFields[f] = guard.AllowedFields[f]
		delete(guard.AllowedFields, f)
	}
	t.Cleanup(func() {
		for n, p := range removed {
			guard.Allowed[n] = p
		}
		for f, v := range removedFields {
			guard.AllowedFields[f] = v
		}
	})
	joined := strings.Join(scan(t, sampleDir, "./good"), "\n") + "\n"
	for _, n := range names {
		if !strings.Contains(joined, ": not allow-listed "+n+"\n") {
			t.Errorf("Allowed entry %s matches no use in the good sample", n)
		}
	}
	for _, f := range fields {
		if !strings.Contains(joined, ": field "+f+"\n") {
			t.Errorf("AllowedFields entry %s matches no assignment in the good sample", f)
		}
	}
}

func isSignal(name string) bool {
	return strings.HasPrefix(name, "go.mau.fi/mautrix-signal/") || name == "go.mau.fi/util/dbutil.NewWithDB"
}

func TestSignalDataPackagesCannotReachTheNetwork(t *testing.T) {
	findings, _, err := guard.DataClosureFindings("..", options(), guard.SignalDataPackages)
	if err != nil {
		t.Fatal(err)
	}
	for _, f := range findings {
		t.Error(f)
	}
}

func TestEveryMauModuleOfTheSignalGoModIsALibraryPrefix(t *testing.T) {
	path := filepath.Join("..", "go.mod")
	raw, err := os.ReadFile(path)
	if err != nil {
		t.Fatal(err)
	}
	mf, err := modfile.Parse(path, raw, nil)
	if err != nil {
		t.Fatal(err)
	}
	found := 0
	for _, r := range mf.Require {
		if !strings.HasPrefix(r.Mod.Path, "go.mau.fi/") && !strings.HasPrefix(r.Mod.Path, "maunium.net/") {
			continue
		}
		found++
		covered := slices.ContainsFunc(guard.LibraryPrefixes, func(p string) bool {
			return r.Mod.Path == p || strings.HasPrefix(r.Mod.Path, p+"/")
		})
		if !covered {
			t.Errorf("%s is a module of the same maintainers as the library but no LibraryPrefixes entry covers it", r.Mod.Path)
		}
	}
	if found == 0 {
		t.Fatal("no go.mau.fi module in sm/go.mod: the test reads the wrong file")
	}
}

func TestTheSignalGuardRefusesTheSampleTypesWithoutTheTestRules(t *testing.T) {
	usePlaces(t)
	got := strings.Join(scan(t, sampleDir, "./good"), "\n")
	for _, field := range []string{"store.Device.EventBuffer", "web.SignalHTTPClient.Transport", "web.SignalUploadHTTPClient.Transport"} {
		if !strings.Contains(got, ": field go.mau.fi/mautrix-signal/pkg/signalmeow/"+field) {
			t.Errorf("%s accepts a type other than the helper's own:\n%s", field, got)
		}
	}
}

// TestEverySignalBypassIsCaught holds the ways around the guard that the reviews found with the Signal library, each line exactly
// its findings: among them calls and copies through library instance fields (cli.GRPC.AuthConn), a read of the previous Transport
// outside the filter's Base field, and the reads that must pass (a library-typed interface such as cli.Store.RecipientStore, uuid
// and string fields, an error, zerolog, a comparison, len, the Base field of the filter stand-in).
func TestEverySignalBypassIsCaught(t *testing.T) {
	const sm = "go.mau.fi/mautrix-signal/pkg/signalmeow"
	old := guard.BaseReadOnlyIn
	guard.BaseReadOnlyIn = map[string]bool{"bad/bypass.filterStandIn.Base": true}
	t.Cleanup(func() { guard.BaseReadOnlyIn = old })
	got := scan(t, sampleDir, "./bypass")
	want := []string{
		"bypass/bypass.go:103: copy of library field " + sm + ".ProvisioningResponse.AllowContinue",
		"bypass/bypass.go:31: library value *" + sm + ".Client converted to interface{SendMessage(context.Context, " +
			"go.mau.fi/mautrix-signal/pkg/libsignalgo.ServiceID, *" + sm + "/protobuf/signalpb.Content) " + sm + ".SendMessageResult}",
		"bypass/bypass.go:33: library type *" + sm + ".Client as type argument of generic",
		"bypass/bypass.go:37: field " + sm + ".Client.SyncContactsOnConnect",
		"bypass/bypass.go:38: field " + sm + ".Client.SyncContactsOnConnect",
		"bypass/bypass.go:41: field " + sm + ".Client.SyncContactsOnConnect",
		"bypass/bypass.go:42: field " + sm + "/web.SignalHTTPClient",
		"bypass/bypass.go:44: field " + sm + "/web.SignalHTTPClient.Transport",
		"bypass/bypass.go:45: field " + sm + "/store.Device.EventBuffer",
		"bypass/bypass.go:46: address of field " + sm + ".Client.SyncContactsOnConnect",
		"bypass/bypass.go:47: copy of library package variable " + sm + "/web.SignalHTTPClient",
		"bypass/bypass.go:49: method Get on library package variable " + sm + "/web.SignalHTTPClient",
		"bypass/bypass.go:50: type assertion on library package variable " + sm + "/web.SignalHTTPClient.Transport",
		"bypass/bypass.go:51: copy of library package variable " + sm + "/web.SignalHTTPClient.Transport",
		"bypass/bypass.go:56: field " + sm + "/store.BufferedEvent.Plaintext",
		"bypass/bypass.go:66: method Invoke on library field " + sm + "/web.GRPCClient.AuthConn",
		"bypass/bypass.go:67: method NewStream on library field " + sm + "/web.GRPCClient.AuthConn",
		"bypass/bypass.go:68: copy of library field " + sm + "/web.GRPCClient.AuthConn",
		"bypass/bypass.go:69: not allow-listed " + sm + "/protobuf/rpc/messages.MessagesClient.ReportMessage",
		"bypass/bypass.go:70: copy of a whole " + sm + ".Client value",
		"bypass/bypass.go:72: type assertion on library field " + sm + "/store.Device.RecipientStore",
		"bypass/bypass.go:73: copy of library package variable " + sm + "/web.SignalHTTPClient.Transport",
		"bypass/bypass.go:74: copy of library package variable " + sm + "/web.SignalHTTPClient.Transport",
		"bypass/bypass.go:97: copy of library field " + sm + ".ProvisioningResponse.AllowContinue",
	}
	if !slices.Equal(got, want) {
		t.Fatalf("findings\n%s\nwant exactly\n%s", strings.Join(got, "\n"), strings.Join(want, "\n"))
	}
}

// TestTheTransportIsReadOnlyAsTheFiltersBase proves the place rule of BaseReadOnlyIn: the real rule names sm/netfilter.Filter.Base
// only, and without the sample's stand-in in the rule the same read (bypass.go:77) is a finding.
func TestTheTransportIsReadOnlyAsTheFiltersBase(t *testing.T) {
	const filterBase = "github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/sm/netfilter.Filter.Base"
	if len(guard.BaseReadOnlyIn) != 1 || !guard.BaseReadOnlyIn[filterBase] {
		t.Fatalf("BaseReadOnlyIn must name exactly %s: %v", filterBase, guard.BaseReadOnlyIn)
	}
	const want = "bypass/bypass.go:77: copy of library package variable go.mau.fi/mautrix-signal/pkg/signalmeow/web.SignalHTTPClient.Transport"
	if got := scan(t, sampleDir, "./bypass"); !slices.Contains(got, want) {
		t.Fatalf("missing %q in:\n%s", want, strings.Join(got, "\n"))
	}
}

// TestOnlyAllowContinueMayBeCalled pins CallableLibraryFuncFields to one entry; the calls in good.go (plain, parenthesised,
// deferred) pass, a copy (bypass.go:97) and a copy through a type alias (bypass.go:103) are findings.
func TestOnlyAllowContinueMayBeCalled(t *testing.T) {
	const allowContinue = "go.mau.fi/mautrix-signal/pkg/signalmeow.ProvisioningResponse.AllowContinue"
	if len(guard.CallableLibraryFuncFields) != 1 || !guard.CallableLibraryFuncFields[allowContinue] {
		t.Fatalf("CallableLibraryFuncFields must name exactly %s: %v", allowContinue, guard.CallableLibraryFuncFields)
	}
}

func interfaceFindings(t *testing.T, dir string, patterns []string, allowed map[string]bool) []string {
	t.Helper()
	out, err := guard.InterfaceFindings(dir, options(), patterns, guard.SignalLibraryTypePatterns, allowed, "OwnSignalInterfaces")
	if err != nil {
		t.Fatal(err)
	}
	return out
}

func TestNoOwnSignalInterfaceIsSatisfiedByALibraryType(t *testing.T) {
	patterns := helperPatterns(t)
	if len(patterns) == 0 {
		t.Skip("no Signal helper package yet")
	}
	if f := interfaceFindings(t, "..", patterns, guard.OwnSignalInterfaces); len(f) > 0 {
		t.Fatalf("interface findings:\n%s", strings.Join(f, "\n"))
	}
}

func TestTheSignalInterfaceTestSeesAnonymousInterfacesAndConstraints(t *testing.T) {
	joined := strings.Join(interfaceFindings(t, sampleDir, []string{"./bypass"}, map[string]bool{}), "\n")
	for _, want := range []string{
		"anonymous interface at bypass/bypass.go:22",
		"anonymous interface at bypass/bypass.go:29",
		"anonymous interface at bypass/bypass.go:29 is satisfied by go.mau.fi/mautrix-signal/pkg/signalmeow.Client",
		"anonymous interface at bypass/bypass.go:22 is satisfied by go.mau.fi/mautrix-signal/pkg/signalmeow.Client",
	} {
		if !strings.Contains(joined, want) {
			t.Errorf("missing finding %q in:\n%s", want, joined)
		}
	}
}

func TestTheSignalHelperHasOnlyReleaseBuildConstraints(t *testing.T) {
	skip := func(rel string) bool {
		name := filepath.Base(rel)
		return name == "testdata" || strings.HasPrefix(name, ".") || strings.HasPrefix(name, "_")
	}
	if f := guard.BuildConstraintFindings("..", skip, guard.AllTargets, true); len(f) > 0 {
		t.Fatalf("build constraints the guard cannot follow:\n%s", strings.Join(f, "\n"))
	}
}

// TestTheGuardDirectoryHoldsOnlyTests keeps sm/guard free of code the guard skips: only _test.go files beside testdata.
func TestTheGuardDirectoryHoldsOnlyTests(t *testing.T) {
	entries, err := os.ReadDir(".")
	if err != nil {
		t.Fatal(err)
	}
	for _, e := range entries {
		switch {
		case e.IsDir() && e.Name() == "testdata":
		case e.IsDir():
			t.Errorf("sm/guard/%s: a directory beside testdata is never scanned", e.Name())
		case !strings.HasSuffix(e.Name(), "_test.go"):
			t.Errorf("sm/guard/%s: only _test.go files belong here", e.Name())
		}
	}
	if f := guard.ImportKeyFindings(guard.AllowedSignalImports, guard.SignalExcludedDirs, guard.SignalImportRoots); len(f) > 0 {
		t.Fatalf("AllowedSignalImports names packages the guard does not scan:\n%s", strings.Join(f, "\n"))
	}
}

func TestAnUnlistedSignalPackageNamesTheSignalList(t *testing.T) {
	got := guard.ImportFindings("AllowedSignalImports", map[string][]string{}, map[string][]string{"sm/x": {}})
	if !slices.Equal(got, []string{"sm/x: package is not in AllowedSignalImports"}) {
		t.Fatalf("got %v", got)
	}
}
