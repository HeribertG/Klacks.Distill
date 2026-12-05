// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package guard

import (
	"os"
	"path/filepath"
	"slices"
	"strings"
	"testing"
)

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
	scanned := []string{"core", "wa", "cmd"}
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
	list := map[string][]string{"core/a": nil, "core/testdata/x": nil, "wa/.hidden": nil, "wa/_x": nil, "sm/guard": nil, "sm/guardian": nil, "sm/cmd/sm-probe/sub": nil}
	got := ImportKeyFindings(list, []string{"sm/guard", "sm/cmd/sm-probe"})
	want := []string{
		"core/testdata/x: package in a directory the guard does not scan",
		"sm/cmd/sm-probe/sub: package in the excluded directory sm/cmd/sm-probe",
		"sm/guard: package in the excluded directory sm/guard",
		"wa/.hidden: package in a directory the guard does not scan",
		"wa/_x: package in a directory the guard does not scan",
	}
	if !slices.Equal(got, want) {
		t.Fatalf("findings\n%s\nwant\n%s", strings.Join(got, "\n"), strings.Join(want, "\n"))
	}
}

func TestTheImportListsNameOnlyScannedPackages(t *testing.T) {
	f := append(ImportKeyFindings(AllowedImports, nil), ImportKeyFindings(AllowedSignalImports, []string{"sm/guard", "sm/cmd/sm-probe"})...)
	if len(f) > 0 {
		t.Fatalf("import list entries for packages the guard does not scan:\n%s", strings.Join(f, "\n"))
	}
}

// TestNoWorkspaceFileReachesTheHelpers refuses a go.work in sm, in the helpers folder and in every folder above it up to the
// repository root (the folder that holds .git, a directory in a clone and a file in a worktree): a workspace could replace a
// library module without a replace line in go.mod. The loads set GOWORK=off as well.
func TestNoWorkspaceFileReachesTheHelpers(t *testing.T) {
	helpers, err := filepath.Abs("..")
	if err != nil {
		t.Fatal(err)
	}
	dirs := []string{filepath.Join(helpers, "sm")}
	for dir := helpers; ; dir = filepath.Dir(dir) {
		dirs = append(dirs, dir)
		if _, err := os.Stat(filepath.Join(dir, ".git")); err == nil {
			break
		}
		if filepath.Dir(dir) == dir {
			t.Fatalf("no .git above %s: the walk would not know where the repository ends", helpers)
		}
	}
	for _, dir := range dirs {
		for _, name := range []string{"go.work", "go.work.sum"} {
			if _, err := os.Stat(filepath.Join(dir, name)); err == nil {
				t.Errorf("%s in %s", name, dir)
			}
		}
	}
}
