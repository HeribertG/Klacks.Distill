// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package guard

import (
	"go/build"
	"go/build/constraint"
	"go/parser"
	"go/token"
	"io/fs"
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

// ImportKeyFindings reports every key of an import list that names a package the guard does not scan: one with a testdata, "."
// or "_" path segment, or one at or below an excluded directory (relative to the module of the list, such as "sm/guard").
func ImportKeyFindings(list map[string][]string, excluded []string) []string {
	var out []string
	for key := range list {
		for _, segment := range strings.Split(key, "/") {
			if hiddenName(segment) {
				out = append(out, key+": package in a directory the guard does not scan")
				break
			}
		}
		for _, ex := range excluded {
			if key == ex || strings.HasPrefix(key, ex+"/") {
				out = append(out, key+": package in the excluded directory "+ex)
			}
		}
	}
	slices.Sort(out)
	return out
}
