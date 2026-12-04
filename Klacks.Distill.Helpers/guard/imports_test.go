// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package guard

import (
	"os"
	"slices"
	"sort"
	"strings"
	"testing"

	"golang.org/x/tools/go/packages"
)

// importFindings compares the imports found with the closed list, in both directions.
func importFindings(allowed, actual map[string][]string) []string {
	var out []string
	for pkg, imports := range actual {
		list, known := allowed[pkg]
		if !known {
			out = append(out, pkg+": package is not in AllowedImports")
			continue
		}
		for _, imp := range imports {
			if !slices.Contains(list, imp) {
				out = append(out, pkg+": new import "+imp)
			}
		}
	}
	for pkg, list := range allowed {
		imports, exists := actual[pkg]
		if !exists {
			out = append(out, pkg+": listed but no longer a package")
			continue
		}
		for _, imp := range list {
			if !slices.Contains(imports, imp) {
				out = append(out, pkg+": stale entry "+imp)
			}
		}
	}
	sort.Strings(out)
	return out
}

func TestImportFindingsReportsNewStaleAndUnlisted(t *testing.T) {
	allowed := map[string][]string{"p": {"a", "b"}, "gone": {"x"}}
	actual := map[string][]string{"p": {"a", "net/http"}, "q": {"y"}}
	want := []string{
		"gone: listed but no longer a package",
		"p: new import net/http",
		"p: stale entry b",
		"q: package is not in AllowedImports",
	}
	if got := importFindings(allowed, actual); !slices.Equal(got, want) {
		t.Fatalf("got\n%s\nwant\n%s", strings.Join(got, "\n"), strings.Join(want, "\n"))
	}
	if got := importFindings(map[string][]string{"p": {"a"}}, map[string][]string{"p": {"a"}}); len(got) != 0 {
		t.Fatalf("identical lists produce findings: %v", got)
	}
}

func actualImports(t *testing.T, patterns ...string) map[string][]string {
	t.Helper()
	out := map[string][]string{}
	for _, tg := range targets {
		cfg := &packages.Config{
			Dir:  "..",
			Env:  append(os.Environ(), "GOOS="+tg.goos, "GOARCH="+tg.goarch, "CGO_ENABLED=0", "GOFLAGS=-mod=readonly"),
			Mode: packages.NeedName | packages.NeedImports,
		}
		pkgs, err := packages.Load(cfg, patterns...)
		if err != nil {
			t.Fatal(err)
		}
		if len(pkgs) == 0 {
			t.Fatalf("no package matched %v", patterns)
		}
		for _, pkg := range pkgs {
			for _, e := range pkg.Errors {
				t.Fatalf("%s (%s/%s): %v", pkg.PkgPath, tg.goos, tg.goarch, e)
			}
			key := strings.TrimPrefix(pkg.PkgPath, ownModule+"/")
			list := out[key]
			for path := range pkg.Imports {
				if rest, own := strings.CutPrefix(path, ownModule+"/"); own {
					path = "./" + rest
				}
				if !slices.Contains(list, path) {
					list = append(list, path)
				}
			}
			if list == nil {
				list = []string{}
			}
			out[key] = list
		}
	}
	return out
}

func TestTheImportsAreAClosedList(t *testing.T) {
	actual := actualImports(t, "./core/...", "./wa/...", "./cmd/...")
	if f := importFindings(AllowedImports, actual); len(f) > 0 {
		t.Fatalf("imports differ from guard/imports.go (a new import needs a reviewed entry, a stale entry must go):\n%s", strings.Join(f, "\n"))
	}
}
