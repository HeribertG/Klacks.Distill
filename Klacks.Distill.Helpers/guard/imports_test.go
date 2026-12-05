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
	actual, err := Imports("..", Options{Targets: AllTargets}, rootPatterns()...)
	if err != nil {
		t.Fatal(err)
	}
	if f := ImportFindings("AllowedImports", AllowedImports, actual); len(f) > 0 {
		t.Fatalf("imports differ from guard/imports.go (a new import needs a reviewed entry, a stale entry must go):\n%s", strings.Join(f, "\n"))
	}
}

func TestNoPackageImportsALibraryAndAReflectiveDecoder(t *testing.T) {
	if f := ReflectiveImportFindings([]map[string][]string{AllowedImports, AllowedSignalImports}, ReflectiveImportExcuses); len(f) > 0 {
		t.Fatalf("a package that imports the library may not decode reflectively (json.Unmarshal(b, cli) writes the client's fields):\n%s", strings.Join(f, "\n"))
	}
}

func TestReflectiveImportFindingsSeesEveryDecoderAndAStaleExcuse(t *testing.T) {
	lists := []map[string][]string{
		{"sm/adapter": {"encoding/json", "go.mau.fi/mautrix-signal/pkg/signalmeow"}, "core/contract": {"encoding/json"}},
		{"wa/x": {"go.mau.fi/whatsmeow/types", "encoding/gob"}, "wa/y": {"go.mau.fi/whatsmeow", "reflect", "unsafe"}},
		{"sm/z": {"go.mau.fi/util/dbutil", "encoding/xml", "encoding/asn1"}},
	}
	want := []string{
		"gone: stale entry in ReflectiveImportExcuses",
		"sm/adapter: imports a library package and encoding/json",
		"sm/z: imports a library package and encoding/xml, encoding/asn1",
		"wa/y: imports a library package and reflect, unsafe",
	}
	if got := ReflectiveImportFindings(lists, map[string]string{"gone": "reason"}); !slices.Equal(got, want) {
		t.Fatalf("got\n%s\nwant\n%s", strings.Join(got, "\n"), strings.Join(want, "\n"))
	}
}
