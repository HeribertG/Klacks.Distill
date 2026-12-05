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
	if f := interfaceFindings(t, "..", []string{"./core/...", "./wa/...", "./cmd/..."}, OwnInterfaces); len(f) > 0 {
		t.Fatalf("interface findings:\n%s", strings.Join(f, "\n"))
	}
}
