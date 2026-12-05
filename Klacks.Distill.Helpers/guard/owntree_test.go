// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package guard

import (
	"go/parser"
	"go/token"
	"io/fs"
	"os"
	"path/filepath"
	"slices"
	"strings"
	"testing"
)

var nativeExtensions = map[string]bool{
	".s": true, ".S": true, ".sx": true, ".c": true, ".cc": true, ".cpp": true, ".cxx": true, ".h": true, ".hh": true, ".hpp": true,
	".m": true, ".mm": true, ".f": true, ".F": true, ".f90": true, ".swig": true, ".swigcxx": true, ".syso": true,
}

// ownTreeFindings lists the files under root that carry native code: assembly, C and the like (a .syso is linked in even
// without cgo) and Go files that import "C". It reads the disk, because with CGO_ENABLED=0 go/packages drops a cgo file before
// the guard sees any tree of it.
func ownTreeFindings(root string) []string {
	var out []string
	_ = filepath.WalkDir(root, func(path string, d fs.DirEntry, err error) error {
		if err != nil {
			out = append(out, path+": "+err.Error())
			return nil
		}
		if d.IsDir() {
			if d.Name() == ".git" {
				return filepath.SkipDir
			}
			return nil
		}
		rel, relErr := filepath.Rel(root, path)
		if relErr != nil {
			rel = path
		}
		rel = filepath.ToSlash(rel)
		switch ext := filepath.Ext(path); {
		case nativeExtensions[ext]:
			out = append(out, rel+": native source file")
		case ext == ".go":
			file, parseErr := parser.ParseFile(token.NewFileSet(), path, nil, parser.ImportsOnly)
			if parseErr != nil {
				out = append(out, rel+": "+parseErr.Error())
				return nil
			}
			for _, imp := range file.Imports {
				if imp.Path.Value == `"C"` {
					out = append(out, rel+`: import "C"`)
				}
			}
		}
		return nil
	})
	slices.Sort(out)
	return out
}

func TestTheGuardLooksAtAllFourTargets(t *testing.T) {
	var got []string
	for _, tg := range AllTargets {
		got = append(got, tg.GOOS+"/"+tg.GOARCH)
	}
	slices.Sort(got)
	want := []string{"linux/amd64", "linux/arm64", "windows/amd64", "windows/arm64"}
	if !slices.Equal(got, want) {
		t.Fatalf("targets %v, want %v: the release is built for all four", got, want)
	}
}

func TestOwnTreeScanFindsNativeCode(t *testing.T) {
	root := t.TempDir()
	files := map[string]string{
		"clean.go":          "package x\n\nimport \"os\"\n\nvar _ = os.Args\n",
		"cgo.go":            "package x\n\n// #include <stdio.h>\nimport \"C\"\n",
		"grouped.go":        "package x\n\nimport (\n\t\"os\"\n\t\"C\"\n)\n",
		"asm_amd64.s":       "TEXT ·f(SB),0,$0\n\tRET\n",
		"sub/native.c":      "int f(void) { return 0; }\n",
		"sub/native.h":      "int f(void);\n",
		"sub/object.syso":   "x",
		"sub/clean.go":      "package sub\n",
		".git/hooked.c":     "not scanned",
		"sub/readme.c.md":   "not native",
		"sub/lowercase.txt": "not native",
	}
	for name, content := range files {
		path := filepath.Join(root, filepath.FromSlash(name))
		if err := os.MkdirAll(filepath.Dir(path), 0o755); err != nil {
			t.Fatal(err)
		}
		if err := os.WriteFile(path, []byte(content), 0o644); err != nil {
			t.Fatal(err)
		}
	}
	got := ownTreeFindings(root)
	want := []string{`asm_amd64.s: native source file`, `cgo.go: import "C"`, `grouped.go: import "C"`, `sub/native.c: native source file`, `sub/native.h: native source file`, `sub/object.syso: native source file`}
	if !slices.Equal(got, want) {
		t.Fatalf("findings\n%s\nwant\n%s", strings.Join(got, "\n"), strings.Join(want, "\n"))
	}
}

func TestTheOwnTreeHasNoNativeCode(t *testing.T) {
	if f := ownTreeFindings(filepath.Join("..")); len(f) > 0 {
		t.Fatalf("native code in the own tree: the guard reads the typed trees of Go code only, and with CGO_ENABLED=0 a cgo file is dropped before it sees it:\n%s", strings.Join(f, "\n"))
	}
}
