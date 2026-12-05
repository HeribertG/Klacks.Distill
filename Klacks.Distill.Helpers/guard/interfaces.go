// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package guard

import (
	"fmt"
	"go/ast"
	"go/token"
	"go/types"
	"path/filepath"
	"sort"
	"strconv"
	"strings"

	"golang.org/x/tools/go/packages"
)

// WhatsAppLibraryTypePatterns are the library packages whose types are tried against the WhatsApp helper's interfaces, beside
// every library package in the import closure of the scanned packages. go.mau.fi/util is not loaded as a whole: its packages
// cannot all be loaded with the helper's go.sum; the ones the helper reaches come in through the closure.
var WhatsAppLibraryTypePatterns = []string{"go.mau.fi/whatsmeow/...", "go.mau.fi/libsignal/..."}

// SignalLibraryTypePatterns are the same for the Signal helper (sm/guard): signalmeow and libsignalgo as a whole; the bridge
// packages of mautrix-signal need modules the helper's go.sum does not have, and nothing of them can reach the helper's code
// except through the closure.
var SignalLibraryTypePatterns = []string{"go.mau.fi/mautrix-signal/pkg/signalmeow/...", "go.mau.fi/mautrix-signal/pkg/libsignalgo/..."}

type declaredInterface struct {
	name  string
	where string
	iface *types.Interface
}

// InterfaceFindings loads the packages matched by patterns (relative to dir) together with the library packages of
// libraryPatterns, for every target of opt, and returns every interface of the own packages that is not in allowed (named
// "importpath.Name", anonymous ones never; listName names the list in the text), every entry of allowed that is not declared, and
// every library type, of libraryPatterns or of the import closure of the own packages, whose value or pointer satisfies one.
func InterfaceFindings(dir string, opt Options, patterns, libraryPatterns []string, allowed map[string]bool, listName string) ([]string, error) {
	absDir, err := filepath.Abs(dir)
	if err != nil {
		return nil, err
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
	for _, tg := range opt.Targets {
		cfg := &packages.Config{
			Dir:  absDir,
			Env:  env(opt, tg),
			Mode: packages.NeedName | packages.NeedFiles | packages.NeedSyntax | packages.NeedTypes | packages.NeedTypesInfo | packages.NeedImports,
		}
		pkgs, err := packages.Load(cfg, append(append([]string{}, patterns...), libraryPatterns...)...)
		if err != nil {
			return nil, err
		}
		var own []*packages.Package
		library := map[string]*types.Package{}
		for _, pkg := range pkgs {
			for _, e := range pkg.Errors {
				return nil, fmt.Errorf("%s (%s/%s): %v", pkg.PkgPath, tg.GOOS, tg.GOARCH, e)
			}
			if isLibrary(pkg.PkgPath) {
				library[pkg.PkgPath] = pkg.Types
			} else {
				own = append(own, pkg)
			}
		}
		for _, pkg := range own {
			addLibraryClosure(pkg.Types, library, map[*types.Package]bool{})
		}
		if len(own) == 0 || len(library) == 0 {
			return nil, fmt.Errorf("loaded %d own and %d library packages for %v", len(own), len(library), patterns)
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
				if d.iface.NumMethods() > 0 {
					add("anonymous interface at " + d.where)
				}
			} else {
				declaredAnywhere[d.name] = true
				if !allowed[d.name] {
					add(d.name + " is not in " + listName)
				}
			}
			label := d.name
			if label == "" {
				label = "anonymous interface at " + d.where
			}
			if d.iface.NumMethods() == 0 || !d.iface.IsMethodSet() {
				continue
			}
			for _, path := range sortedKeys(library) {
				scope := library[path].Scope()
				for _, objName := range scope.Names() {
					tn, ok := scope.Lookup(objName).(*types.TypeName)
					if !ok || tn.IsAlias() {
						continue
					}
					if named, ok := tn.Type().(*types.Named); ok && named.TypeParams().Len() > 0 {
						continue
					}
					if types.Implements(tn.Type(), d.iface) || types.Implements(types.NewPointer(tn.Type()), d.iface) {
						add(label + " is satisfied by " + path + "." + tn.Name())
					}
				}
			}
		}
	}
	for name := range allowed {
		if !declaredAnywhere[name] {
			add(name + " is listed in " + listName + " but not declared")
		}
	}
	sort.Strings(out)
	return out, nil
}

// addLibraryClosure adds every library package that p imports, directly or through other packages, to library.
func addLibraryClosure(p *types.Package, library map[string]*types.Package, visited map[*types.Package]bool) {
	if p == nil || visited[p] {
		return
	}
	visited[p] = true
	for _, imp := range p.Imports() {
		if isLibrary(imp.Path()) {
			if _, known := library[imp.Path()]; !known {
				library[imp.Path()] = imp
			}
		}
		addLibraryClosure(imp, library, visited)
	}
}

func sortedKeys(m map[string]*types.Package) []string {
	keys := make([]string, 0, len(m))
	for k := range m {
		keys = append(keys, k)
	}
	sort.Strings(keys)
	return keys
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
