// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package guard

import (
	"go/ast"
	"go/token"
	"go/types"
	"os"
	"path/filepath"
	"sort"
	"strconv"
	"strings"
	"testing"

	"golang.org/x/tools/go/packages"
)

// libraryTypePatterns are the library packages whose types are tried against the helper's interfaces. go.mau.fi/util is left
// out: its packages cannot all be loaded with the helper's go.sum, and the helper imports none of them (AllowedImports).
var libraryTypePatterns = []string{"go.mau.fi/whatsmeow/...", "go.mau.fi/libsignal/..."}

type declaredInterface struct {
	name  string
	where string
	iface *types.Interface
}

// InterfaceFindings loads the packages matched by patterns (relative to dir) together with the library packages, for every
// target, and returns every interface of the own packages that is not listed in allowed (named "importpath.Name", anonymous
// ones never), every entry of allowed that is not declared, and every library type whose value or pointer satisfies one.
func InterfaceFindings(t *testing.T, dir string, patterns []string, allowed map[string]bool) []string {
	t.Helper()
	absDir, err := filepath.Abs(dir)
	if err != nil {
		t.Fatal(err)
	}
	seen := map[string]bool{}
	var out []string
	add := func(text string) {
		if !seen[text] {
			seen[text] = true
			out = append(out, text)
		}
	}
	declaredAnywhere := map[string]bool{}
	for _, tg := range targets {
		cfg := &packages.Config{
			Dir:  absDir,
			Env:  append(os.Environ(), "GOOS="+tg.goos, "GOARCH="+tg.goarch, "CGO_ENABLED=0", "GOFLAGS=-mod=readonly"),
			Mode: packages.NeedName | packages.NeedFiles | packages.NeedSyntax | packages.NeedTypes | packages.NeedTypesInfo | packages.NeedImports,
		}
		pkgs, err := packages.Load(cfg, append(append([]string{}, patterns...), libraryTypePatterns...)...)
		if err != nil {
			t.Fatal(err)
		}
		var own, library []*packages.Package
		for _, pkg := range pkgs {
			for _, e := range pkg.Errors {
				t.Fatalf("%s (%s/%s): %v", pkg.PkgPath, tg.goos, tg.goarch, e)
			}
			if isLibrary(pkg.PkgPath) {
				library = append(library, pkg)
			} else {
				own = append(own, pkg)
			}
		}
		if len(own) == 0 || len(library) == 0 {
			t.Fatalf("loaded %d own and %d library packages for %v", len(own), len(library), patterns)
		}
		var declared []declaredInterface
		for _, pkg := range own {
			for _, file := range pkg.Syntax {
				name := pkg.Fset.File(file.Pos()).Name()
				if strings.HasSuffix(name, "_test.go") {
					continue
				}
				if rel, err := filepath.Rel(absDir, name); err == nil {
					name = filepath.ToSlash(rel)
				}
				declared = append(declared, interfacesOf(pkg, file, name)...)
			}
		}
		for _, d := range declared {
			if d.iface == nil {
				continue
			}
			if d.name == "" {
				add("anonymous interface at " + d.where)
			} else {
				declaredAnywhere[d.name] = true
				if !allowed[d.name] {
					add(d.name + " is not in OwnInterfaces")
				}
			}
			label := d.name
			if label == "" {
				label = "anonymous interface at " + d.where
			}
			if d.iface.NumMethods() == 0 || !d.iface.IsMethodSet() {
				continue
			}
			for _, lib := range library {
				scope := lib.Types.Scope()
				for _, objName := range scope.Names() {
					tn, ok := scope.Lookup(objName).(*types.TypeName)
					if !ok || tn.IsAlias() {
						continue
					}
					if named, ok := tn.Type().(*types.Named); ok && named.TypeParams().Len() > 0 {
						continue
					}
					if types.Implements(tn.Type(), d.iface) || types.Implements(types.NewPointer(tn.Type()), d.iface) {
						add(label + " is satisfied by " + lib.PkgPath + "." + tn.Name())
					}
				}
			}
		}
	}
	for name := range allowed {
		if !declaredAnywhere[name] {
			add(name + " is listed in OwnInterfaces but not declared")
		}
	}
	sort.Strings(out)
	return out
}

func interfacesOf(pkg *packages.Package, file *ast.File, fileName string) []declaredInterface {
	var out []declaredInterface
	named := map[*ast.InterfaceType]bool{}
	ast.Inspect(file, func(n ast.Node) bool {
		switch v := n.(type) {
		case *ast.TypeSpec:
			it, ok := v.Type.(*ast.InterfaceType)
			if !ok {
				return true
			}
			named[it] = true
			def := pkg.TypesInfo.Defs[v.Name]
			if def == nil {
				return true
			}
			iface, _ := def.Type().Underlying().(*types.Interface)
			out = append(out, declaredInterface{name: pkg.PkgPath + "." + v.Name.Name, where: position(pkg.Fset, fileName, v.Pos()), iface: iface})
		case *ast.InterfaceType:
			if named[v] {
				return true
			}
			tv, ok := pkg.TypesInfo.Types[v]
			if !ok {
				return true
			}
			iface, _ := tv.Type.Underlying().(*types.Interface)
			out = append(out, declaredInterface{where: position(pkg.Fset, fileName, v.Pos()), iface: iface})
		}
		return true
	})
	return out
}

func position(fset *token.FileSet, fileName string, pos token.Pos) string {
	return fileName + ":" + strconv.Itoa(fset.Position(pos).Line)
}

func TestAnOwnInterfaceThatALibraryTypeSatisfiesIsCaught(t *testing.T) {
	joined := strings.Join(InterfaceFindings(t, "testdata/bad", []string{"."}, map[string]bool{"bad.presenceSender": true, "bad.harmless": true}), "\n")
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
	joined := strings.Join(InterfaceFindings(t, "testdata/bad", []string{"."}, map[string]bool{"bad.harmless": true, "bad.gone": true}), "\n")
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
	if f := InterfaceFindings(t, "..", []string{"./core/...", "./wa/...", "./cmd/..."}, OwnInterfaces); len(f) > 0 {
		t.Fatalf("interface findings:\n%s", strings.Join(f, "\n"))
	}
}
