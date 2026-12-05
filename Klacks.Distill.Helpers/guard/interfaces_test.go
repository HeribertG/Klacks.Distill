// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package guard

import (
	"strings"
	"testing"
)

// interfaceFindings runs InterfaceFindings over the WhatsApp side for all four targets and fails the test on a load error.
func interfaceFindings(t *testing.T, dir string, patterns []string, allowed map[string]bool) []string {
	t.Helper()
	out, err := InterfaceFindings(dir, Options{Targets: AllTargets}, patterns, WhatsAppLibraryTypePatterns, allowed, "OwnInterfaces")
	if err != nil {
		t.Fatal(err)
	}
	return out
}

func TestAnOwnInterfaceThatALibraryTypeSatisfiesIsCaught(t *testing.T) {
	joined := strings.Join(interfaceFindings(t, "testdata/bad", []string{"."}, map[string]bool{"bad.presenceSender": true, "bad.harmless": true}), "\n")
	for _, want := range []string{
		"bad.presenceSender is satisfied by go.mau.fi/whatsmeow.Client",
		"anonymous interface at limit.go:",
	} {
		if !strings.Contains(joined, want) {
			t.Errorf("missing finding %q in:\n%s", want, joined)
		}
	}
	if strings.Contains(joined, "bad.harmless") {
		t.Errorf("an interface no library type satisfies is reported:\n%s", joined)
	}
}

func TestAnUnlistedInterfaceAndAStaleEntryAreFindings(t *testing.T) {
	joined := strings.Join(interfaceFindings(t, "testdata/bad", []string{"."}, map[string]bool{"bad.harmless": true, "bad.gone": true}), "\n")
	for _, want := range []string{
		"bad.presenceSender is not in OwnInterfaces",
		"bad.gone is listed in OwnInterfaces but not declared",
	} {
		if !strings.Contains(joined, want) {
			t.Errorf("missing finding %q in:\n%s", want, joined)
		}
	}
	if strings.Contains(joined, "bad.harmless is not in") {
		t.Errorf("a listed interface is reported as unlisted:\n%s", joined)
	}
}

func TestNoOwnInterfaceIsSatisfiedByALibraryType(t *testing.T) {
	if f := interfaceFindings(t, "..", rootPatterns(), OwnInterfaces); len(f) > 0 {
		t.Fatalf("interface findings:\n%s", strings.Join(f, "\n"))
	}
}

func TestAMethodlessAnonymousInterfaceIsNoFinding(t *testing.T) {
	got := map[string]bool{}
	for _, f := range interfaceFindings(t, "testdata/bad", []string{"."}, map[string]bool{"bad.presenceSender": true, "bad.harmless": true}) {
		if where, ok := strings.CutPrefix(f, "anonymous interface at methodless.go:"); ok {
			got[strings.SplitN(where, " ", 2)[0]] = true
		}
	}
	if len(got) != 1 || !got["10"] {
		t.Fatalf("only the interface with an embedded method set (line 10) is a finding, not interface{} (9) or ~string (7): %v", got)
	}
}
