// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package guard

import (
	"os"
	"path/filepath"
	"slices"
	"strings"
	"testing"
)

// rootPatterns returns "./root/..." for every scanned root of the root module.
func rootPatterns() []string {
	var out []string
	for _, r := range ScannedRoots {
		out = append(out, "./"+r+"/...")
	}
	return out
}

func writeFiles(t *testing.T, root string, files map[string]string) {
	t.Helper()
	for name, content := range files {
		path := filepath.Join(root, filepath.FromSlash(name))
		if err := os.MkdirAll(filepath.Dir(path), 0o755); err != nil {
			t.Fatal(err)
		}
		if err := os.WriteFile(path, []byte(content), 0o644); err != nil {
			t.Fatal(err)
		}
	}
}

func TestBuildConstraintFindingsRefusesTagsThatHideAFile(t *testing.T) {
	root := t.TempDir()
	writeFiles(t, root, map[string]string{
		"plain.go":          "package x\n",
		"x_windows.go":      "package x\n",
		"other.go":          "//go:build !linux\n\npackage x\n",
		"cgo.go":            "//go:build cgo && go1.27\n\npackage x\n",
		"custom.go":         "//go:build evil\n\npackage x\n",
		"ignored.go":        "//go:build ignore\n\npackage x\n",
		"darwin.go":         "//go:build darwin\n\npackage x\n",
		"x_darwin.go":       "package x\n",
		"both.go":           "//go:build linux && windows\n\npackage x\n",
		"late.go":           "//go:build linux && evil\n\npackage x\n",
		"plus.go":           "// +build linux\n\npackage x\n",
		"custom_test.go":    "//go:build evil\n\npackage x\n",
		"skipped/custom.go": "//go:build evil\n\npackage x\n",
	})
	got := BuildConstraintFindings(root, func(rel string) bool { return rel == "skipped" }, AllTargets, false)
	want := []string{
		"both.go: built for no release target, the guard never sees it",
		"cgo.go: built for no release target, the guard never sees it",
		"custom.go: build tag evil",
		"custom.go: built for no release target, the guard never sees it",
		"darwin.go: build tag darwin",
		"darwin.go: built for no release target, the guard never sees it",
		"ignored.go: build tag ignore",
		"ignored.go: built for no release target, the guard never sees it",
		"late.go: build tag evil",
		"late.go: built for no release target, the guard never sees it",
		"plus.go: // +build line",
		"x_darwin.go: built for no release target, the guard never sees it",
	}
	if !slices.Equal(got, want) {
		t.Fatalf("findings\n%s\nwant\n%s", strings.Join(got, "\n"), strings.Join(want, "\n"))
	}
}

func TestTheHelperCodeHasOnlyReleaseBuildConstraints(t *testing.T) {
	scanned := ScannedRoots
	skip := func(rel string) bool {
		return (!strings.Contains(rel, "/") && !slices.Contains(scanned, rel)) || hiddenName(filepath.Base(rel))
	}
	if f := BuildConstraintFindings("..", skip, AllTargets, false); len(f) > 0 {
		t.Fatalf("build constraints the guard cannot follow:\n%s", strings.Join(f, "\n"))
	}
}

func TestNoDirectoryOfTheHelpersIsOutsideEveryScan(t *testing.T) {
	if f := HiddenDirFindings("..", []string{"guard/testdata", "sm/guard/testdata"}); len(f) > 0 {
		t.Fatalf("directories the go tool leaves out of ./... (a package there would be imported unscanned):\n%s", strings.Join(f, "\n"))
	}
}

func TestImportKeyFindingsRefusesUnscannedPackages(t *testing.T) {
	list := map[string][]string{
		"core/a": {"./core/b", "./sm/guard/x", "./internal/headers", "fmt"}, "core/testdata/x": nil, "wa/.hidden": nil, "wa/_x": nil,
		"sm/guard": nil, "sm/guardian": {"./sm/cmd/sm-probe"}, "sm/cmd/sm-probe/sub": nil, "other/x": nil,
	}
	got := ImportKeyFindings(list, []string{"sm/guard", "sm/cmd/sm-probe"}, []string{"core", "wa", "sm"})
	want := []string{
		"core/a imports ./internal/headers: package outside the scanned roots",
		"core/a imports ./sm/guard/x: package in the excluded directory sm/guard",
		"core/testdata/x: package in a directory the guard does not scan",
		"other/x: package outside the scanned roots",
		"sm/cmd/sm-probe/sub: package in the excluded directory sm/cmd/sm-probe",
		"sm/guard: package in the excluded directory sm/guard",
		"sm/guardian imports ./sm/cmd/sm-probe: package in the excluded directory sm/cmd/sm-probe",
		"wa/.hidden: package in a directory the guard does not scan",
		"wa/_x: package in a directory the guard does not scan",
	}
	if !slices.Equal(got, want) {
		t.Fatalf("findings\n%s\nwant\n%s", strings.Join(got, "\n"), strings.Join(want, "\n"))
	}
}

func TestTheImportListsNameOnlyScannedPackages(t *testing.T) {
	f := append(ImportKeyFindings(AllowedImports, nil, ScannedRoots), ImportKeyFindings(AllowedSignalImports, SignalExcludedDirs, SignalImportRoots)...)
	if len(f) > 0 {
		t.Fatalf("import list entries for packages the guard does not scan:\n%s", strings.Join(f, "\n"))
	}
}

func TestNoForkByWorkspaceOrVendorReachesTheHelpers(t *testing.T) {
	if f := ForkFindings(".."); len(f) > 0 {
		t.Fatalf("a vendor folder or a workspace file is a fork by another name:\n%s", strings.Join(f, "\n"))
	}
}

func TestForkFindingsWalksUpToTheRepositoryRoot(t *testing.T) {
	repo := t.TempDir()
	helpers := filepath.Join(repo, "a", "helpers")
	writeFiles(t, filepath.Dir(repo), map[string]string{
		"go.work": "above the repository, not reported",
	})
	writeFiles(t, repo, map[string]string{
		".git":                    "gitdir: elsewhere",
		"go.work":                 "go 1.27",
		"a/go.work.sum":           "",
		"a/helpers/vendor/m.txt":  "",
		"a/helpers/sm/go.work":    "go 1.27",
		"a/helpers/sm/vendor/x":   "",
		"a/helpers/core/go.work":  "below, not a workspace of the helpers' modules",
		"a/helpers/sm/sub/go.mod": "",
	})
	var got []string
	for _, f := range ForkFindings(helpers) {
		rel, err := filepath.Rel(repo, f)
		if err != nil {
			t.Fatal(err)
		}
		got = append(got, filepath.ToSlash(rel))
	}
	want := []string{"a/go.work.sum", "a/helpers/sm/go.work", "a/helpers/sm/vendor", "a/helpers/vendor", "go.work"}
	if !slices.Equal(got, want) {
		t.Fatalf("findings %v, want %v", got, want)
	}
}
