// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package guard

import (
	"slices"
	"strings"
	"testing"
)

func TestImportFindingsReportsNewStaleAndUnlisted(t *testing.T) {
	allowed := map[string][]string{"p": {"a", "b"}, "gone": {"x"}}
	actual := map[string][]string{"p": {"a", "net/http"}, "q": {"y"}}
	want := []string{
		"gone: listed but no longer a package",
		"p: new import net/http",
		"p: stale entry b",
		"q: package is not in AllowedImports",
	}
	if got := ImportFindings("AllowedImports", allowed, actual); !slices.Equal(got, want) {
		t.Fatalf("got\n%s\nwant\n%s", strings.Join(got, "\n"), strings.Join(want, "\n"))
	}
	if got := ImportFindings("AllowedImports", map[string][]string{"p": {"a"}}, map[string][]string{"p": {"a"}}); len(got) != 0 {
		t.Fatalf("identical lists produce findings: %v", got)
	}
}

func TestTheImportsAreAClosedList(t *testing.T) {
	actual, err := Imports("..", Options{Targets: AllTargets}, "./core/...", "./wa/...", "./cmd/...")
	if err != nil {
		t.Fatal(err)
	}
	if f := ImportFindings("AllowedImports", AllowedImports, actual); len(f) > 0 {
		t.Fatalf("imports differ from guard/imports.go (a new import needs a reviewed entry, a stale entry must go):\n%s", strings.Join(f, "\n"))
	}
}
