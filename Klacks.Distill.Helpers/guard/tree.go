// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package guard

import (
	"go/build"
	"go/build/constraint"
	"go/parser"
	"go/token"
	"io/fs"
	"os"
	"path/filepath"
	"regexp"
	"slices"
	"strings"
)

// releaseOS and releaseArch are the only platform terms a build constraint of helper code may use; with "cgo" and a Go version
// they are the whole vocabulary. A custom tag (or "ignore") would hide a file from every scan, because the guard loads without
// tags.
var (
	releaseOS   = []string{"windows", "linux"}
	releaseArch = []string{"amd64", "arm64"}
	goVersion   = regexp.MustCompile(`^go1\.[0-9]+$`)
)

// BuildConstraintFindings reads every non-test Go file under root from the disk (skipDir tells which directories, relative to
// root with slashes, to leave out with their subtree) and reports a "// +build" line, a //go:build term outside the release
// vocabulary, and a file that no target of targets (with cgo as given) would build, such as "//go:build darwin", a _darwin.go
// suffix or "linux && windows": the guard could not see such a file, and a build for another platform could still use it.
func BuildConstraintFindings(root string, skipDir func(rel string) bool, targets []Target, cgo bool) []string {
	var out []string
	_ = filepath.WalkDir(root, func(path string, d fs.DirEntry, err error) error {
		rel, _ := filepath.Rel(root, path)
		rel = filepath.ToSlash(rel)
		if err != nil {
			out = append(out, rel+": "+err.Error())
			return nil
		}
		if d.IsDir() {
			if rel != "." && skipDir(rel) {
				return filepath.SkipDir
			}
			return nil
		}
		if !strings.HasSuffix(rel, ".go") || strings.HasSuffix(rel, "_test.go") {
			return nil
		}
		out = append(out, constraintFindings(path, rel)...)
		matched := false
		for _, tg := range targets {
			ctx := build.Default
			ctx.GOOS, ctx.GOARCH, ctx.CgoEnabled, ctx.BuildTags, ctx.ToolTags = tg.GOOS, tg.GOARCH, cgo, nil, nil
			if ok, err := ctx.MatchFile(filepath.Dir(path), filepath.Base(path)); err == nil && ok {
				matched = true
				break
			}
		}
		if !matched {
			out = append(out, rel+": built for no release target, the guard never sees it")
		}
		return nil
	})
	slices.Sort(out)
	return out
}

func constraintFindings(path, rel string) []string {
	file, err := parser.ParseFile(token.NewFileSet(), path, nil, parser.PackageClauseOnly|parser.ParseComments)
	if err != nil {
		return []string{rel + ": " + err.Error()}
	}
	var out []string
	for _, group := range file.Comments {
		if group.Pos() > file.Package {
			break
		}
		for _, c := range group.List {
			switch {
			case constraint.IsPlusBuild(c.Text):
				out = append(out, rel+": // +build line")
			case constraint.IsGoBuild(c.Text):
				expr, err := constraint.Parse(c.Text)
				if err != nil {
					out = append(out, rel+": "+err.Error())
					continue
				}
				for _, tag := range constraintTags(expr) {
					if !slices.Contains(releaseOS, tag) && !slices.Contains(releaseArch, tag) && tag != "cgo" && !goVersion.MatchString(tag) {
						out = append(out, rel+": build tag "+tag)
					}
				}
			}
		}
	}
	return out
}

// constraintTags returns every tag of expr (Eval would stop at the first operand that decides).
func constraintTags(expr constraint.Expr) []string {
	switch e := expr.(type) {
	case *constraint.TagExpr:
		return []string{e.Tag}
	case *constraint.NotExpr:
		return constraintTags(e.X)
	case *constraint.AndExpr:
		return append(constraintTags(e.X), constraintTags(e.Y)...)
	case *constraint.OrExpr:
		return append(constraintTags(e.X), constraintTags(e.Y)...)
	}
	return nil
}

// HiddenDirFindings reports every directory under root (relative, with slashes) that the go tool leaves out of "./..." while a
// package in it could still be imported: testdata, and names starting with "." or "_". allowed lists the ones that may exist
// (the guard's own testdata).
func HiddenDirFindings(root string, allowed []string) []string {
	var out []string
	_ = filepath.WalkDir(root, func(path string, d fs.DirEntry, err error) error {
		if err != nil || !d.IsDir() {
			return nil
		}
		rel, _ := filepath.Rel(root, path)
		rel = filepath.ToSlash(rel)
		if rel == "." || !hiddenName(d.Name()) {
			return nil
		}
		if !slices.Contains(allowed, rel) {
			out = append(out, rel+": directory outside every scan")
		}
		return filepath.SkipDir
	})
	slices.Sort(out)
	return out
}

func hiddenName(name string) bool {
	return name == "testdata" || strings.HasPrefix(name, ".") || strings.HasPrefix(name, "_")
}

// ImportKeyFindings reports every package of an import list, a key or an own import ("./path") among the values, that the guard
// does not scan: one with a testdata, "." or "_" path segment, one at or below an excluded directory (relative to the helpers
// folder, such as "sm/guard"), or one outside every scanned root ("core", "sm", ...). An own import of an unscanned package would
// bring unchecked code into a checked one.
func ImportKeyFindings(list map[string][]string, excluded, roots []string) []string {
	var out []string
	check := func(where, path string) {
		for _, segment := range strings.Split(path, "/") {
			if hiddenName(segment) {
				out = append(out, where+": package in a directory the guard does not scan")
				return
			}
		}
		for _, ex := range excluded {
			if path == ex || strings.HasPrefix(path, ex+"/") {
				out = append(out, where+": package in the excluded directory "+ex)
				return
			}
		}
		if !slices.ContainsFunc(roots, func(r string) bool { return path == r || strings.HasPrefix(path, r+"/") }) {
			out = append(out, where+": package outside the scanned roots")
		}
	}
	for key, imports := range list {
		check(key, key)
		for _, imp := range imports {
			if rest, own := strings.CutPrefix(imp, "./"); own {
				check(key+" imports "+imp, rest)
			}
		}
	}
	slices.Sort(out)
	return out
}

// ScannedRoots are the folders of the root module the root guard scans; SignalImportRoots are the folders the Signal helper may
// import from (its own sm and the shared core); SignalExcludedDirs are the sm folders the Signal guard leaves out.
var (
	ScannedRoots       = []string{"core", "wa", "cmd", "contract"}
	SignalImportRoots  = []string{"sm", "core"}
	SignalExcludedDirs = []string{"sm/guard", "sm/cmd/sm-probe"}
)

// ForkFindings returns the path of every vendor folder of the two helper modules (helpers and helpers/sm) and of every go.work
// or go.work.sum in helpers/sm, helpers and each folder above up to the repository root (the folder that holds .git, a directory
// in a clone and a file in a worktree). A workspace could swap a library module without a replace line in go.mod. Without a .git
// above helpers the walk stops at the file system root.
func ForkFindings(helpers string) []string {
	var out []string
	exists := func(path string) {
		if _, err := os.Stat(path); err == nil {
			out = append(out, path)
		}
	}
	sm := filepath.Join(helpers, "sm")
	exists(filepath.Join(helpers, "vendor"))
	exists(filepath.Join(sm, "vendor"))
	dirs := []string{sm}
	for dir := helpers; ; dir = filepath.Dir(dir) {
		dirs = append(dirs, dir)
		if _, err := os.Stat(filepath.Join(dir, ".git")); err == nil || filepath.Dir(dir) == dir {
			break
		}
	}
	for _, dir := range dirs {
		exists(filepath.Join(dir, "go.work"))
		exists(filepath.Join(dir, "go.work.sum"))
	}
	slices.Sort(out)
	return out
}
