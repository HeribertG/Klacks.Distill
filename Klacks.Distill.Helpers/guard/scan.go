// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package guard

import (
	"fmt"
	"go/ast"
	"go/token"
	"go/types"
	"os"
	"path/filepath"
	"slices"
	"sort"
	"strconv"
	"strings"

	"golang.org/x/tools/go/packages"
)

// Options says how the helper packages are loaded: CGO is true only for the Signal helper's module, which needs a C
// compiler for its target; Targets are the GOOS/GOARCH pairs to type-check.
type Options struct {
	CGO     bool
	Targets []Target
}

// Target is one platform the guard type-checks.
type Target struct{ GOOS, GOARCH string }

// AllTargets are the four platforms of the helpers.
var AllTargets = []Target{{"windows", "arm64"}, {"windows", "amd64"}, {"linux", "amd64"}, {"linux", "arm64"}}

var forbiddenImports = map[string]bool{"reflect": true, "unsafe": true, "plugin": true}
var forbiddenFileCalls = map[string]bool{"os.Create": true, "os.WriteFile": true, "os.OpenFile": true, "os.CreateTemp": true, "os.MkdirTemp": true, "os/exec.Command": true, "os/exec.CommandContext": true, "os.StartProcess": true}

// keptGoFlags are the only flags of the caller's GOFLAGS a load keeps; every other one (-tags, -modfile, -mod, -overlay, ...) could
// change which files the guard sees.
var keptGoFlags = []string{"-buildvcs=false"}

// env is the environment of one load: the target, cgo as the options say, GOFLAGS of -mod=readonly plus the kept flags of the
// caller's own GOFLAGS, no workspace file (GOWORK=off) and no external package driver (GOPACKAGESDRIVER=off), so neither the
// caller's environment nor a go.work can change what is scanned.
func env(opt Options, tg Target) []string {
	cgo := "0"
	if opt.CGO {
		cgo = "1"
	}
	flags := []string{"-mod=readonly"}
	for _, f := range strings.Fields(os.Getenv("GOFLAGS")) {
		if slices.Contains(keptGoFlags, f) && !slices.Contains(flags, f) {
			flags = append(flags, f)
		}
	}
	return append(os.Environ(), "GOOS="+tg.GOOS, "GOARCH="+tg.GOARCH, "CGO_ENABLED="+cgo, "GOFLAGS="+strings.Join(flags, " "), "GOWORK=off", "GOPACKAGESDRIVER=off")
}

// Scan walks the packages matched by patterns (relative to dir) and returns every violation as text; load errors are returned
// as error.
func Scan(dir string, opt Options, patterns ...string) ([]string, error) {
	if len(patterns) == 0 {
		return nil, fmt.Errorf("no pattern given for %s", dir)
	}
	absDir, err := filepath.Abs(dir)
	if err != nil {
		return nil, err
	}
	seen := map[string]bool{}
	var out []string
	for _, tg := range opt.Targets {
		cfg := &packages.Config{
			Dir:  absDir,
			Env:  env(opt, tg),
			Mode: packages.NeedName | packages.NeedFiles | packages.NeedSyntax | packages.NeedTypes | packages.NeedTypesInfo | packages.NeedImports,
		}
		pkgs, err := packages.Load(cfg, patterns...)
		if err != nil {
			return nil, err
		}
		if len(pkgs) == 0 {
			return nil, fmt.Errorf("no package matched %v in %s", patterns, dir)
		}
		for _, pkg := range pkgs {
			for _, e := range pkg.Errors {
				return nil, fmt.Errorf("%s (%s/%s): %v", pkg.PkgPath, tg.GOOS, tg.GOARCH, e)
			}
			for _, file := range pkg.Syntax {
				name := pkg.Fset.File(file.Pos()).Name()
				if strings.HasSuffix(name, "_test.go") {
					continue
				}
				if rel, err := filepath.Rel(absDir, name); err == nil {
					name = filepath.ToSlash(rel)
				}
				for _, f := range inspectFile(pkg.TypesInfo, pkg.Fset, file, name) {
					if !seen[f] {
						seen[f] = true
						out = append(out, f)
					}
				}
			}
		}
	}
	sort.Strings(out)
	return out, nil
}

func inspectFile(info *types.Info, fset *token.FileSet, file *ast.File, name string) []string {
	var out []string
	report := func(n ast.Node, text string) {
		out = append(out, name+":"+strconv.Itoa(fset.Position(n.Pos()).Line)+": "+text)
	}
	for _, imp := range file.Imports {
		path := strings.Trim(imp.Path.Value, `"`)
		if forbiddenImports[path] {
			report(imp, "import "+imp.Path.Value)
		}
		if imp.Name != nil && imp.Name.Name == "." && isLibrary(path) {
			report(imp, "dot import of "+path)
		}
	}
	for _, group := range file.Comments {
		for _, c := range group.List {
			if strings.HasPrefix(c.Text, "//go:linkname") {
				report(c, "go:linkname")
			}
		}
	}
	for _, decl := range file.Decls {
		enclosing := ""
		if fd, ok := decl.(*ast.FuncDecl); ok {
			if obj := info.Defs[fd.Name]; obj != nil && obj.Pkg() != nil {
				enclosing = qualified(obj)
			}
		}
		ast.Inspect(decl, func(n ast.Node) bool {
			switch v := n.(type) {
			case *ast.SelectorExpr:
				checkSelector(info, v, enclosing, report)
				checkPackageVarMethod(info, v, report)
			case *ast.AssignStmt:
				for i, lhs := range v.Lhs {
					full := writtenName(info, lhs)
					if full == "" {
						continue
					}
					if v.Tok != token.ASSIGN || len(v.Lhs) != len(v.Rhs) || !allowedValue(info, full, v.Rhs[i]) {
						report(v, "field "+full)
					}
				}
			case *ast.RangeStmt:
				if v.Tok == token.ASSIGN {
					for _, e := range []ast.Expr{v.Key, v.Value} {
						if full := writtenName(info, e); e != nil && full != "" {
							report(v, "field "+full)
						}
					}
				}
			case *ast.IncDecStmt:
				if full := writtenName(info, v.X); full != "" {
					report(v, "field "+full)
				}
			case *ast.UnaryExpr:
				if v.Op == token.AND {
					if full := writtenName(info, v.X); full != "" {
						report(v, "address of field "+full)
					}
				}
			case *ast.CompositeLit:
				checkCompositeLit(info, v, report)
			}
			return true
		})
		checkPackageVarCopies(info, decl, report)
		conversionFindings(info, decl, report)
	}
	return out
}

// places writes a set of places as text: the one entry as it is, several sorted and joined with " or ".
func places(set map[string]bool) string {
	var names []string
	for name := range set {
		names = append(names, name)
	}
	slices.Sort(names)
	return strings.Join(names, " or ")
}

func checkSelector(info *types.Info, v *ast.SelectorExpr, enclosing string, report func(ast.Node, string)) {
	obj := info.Uses[v.Sel]
	if obj == nil || obj.Pkg() == nil {
		return
	}
	full := qualified(obj)
	if forbiddenFileCalls[full] {
		report(v, full)
	}
	if !isLibrary(obj.Pkg().Path()) || isData(obj.Pkg().Path()) || !obj.Exported() {
		return
	}
	if _, ok := obj.(*types.Func); !ok {
		return
	}
	purpose, ok := Allowed[full]
	switch {
	case !ok:
		report(v, "not allow-listed "+full)
	case purpose == PurposeUnlink && !UnlinkOnlyIn[enclosing]:
		report(v, full+" outside "+places(UnlinkOnlyIn))
	case purpose == PurposeLink && !LinkOnlyIn[enclosing]:
		report(v, full+" outside "+places(LinkOnlyIn))
	case purpose == PurposeForget && !ForgetOnlyIn[enclosing]:
		report(v, full+" outside "+places(ForgetOnlyIn))
	}
}

func checkCompositeLit(info *types.Info, lit *ast.CompositeLit, report func(ast.Node, string)) {
	tv, ok := info.Types[lit]
	if !ok {
		return
	}
	named, ok := tv.Type.(*types.Named)
	if !ok || named.Obj().Pkg() == nil || !isLibrary(named.Obj().Pkg().Path()) || isData(named.Obj().Pkg().Path()) {
		return
	}
	if _, isStruct := named.Underlying().(*types.Struct); !isStruct {
		return
	}
	owner := named.Obj().Pkg().Path() + "." + named.Obj().Name()
	for _, elt := range lit.Elts {
		kv, ok := elt.(*ast.KeyValueExpr)
		if !ok {
			report(elt, "unkeyed literal of "+owner)
			continue
		}
		key, ok := kv.Key.(*ast.Ident)
		if !ok {
			continue
		}
		full := owner + "." + key.Name
		if !allowedValue(info, full, kv.Value) {
			report(kv, "field "+full)
		}
	}
}

func qualified(obj types.Object) string {
	if fn, ok := obj.(*types.Func); ok {
		if sig, ok := fn.Type().(*types.Signature); ok && sig.Recv() != nil {
			recv := sig.Recv().Type()
			if p, ok := recv.(*types.Pointer); ok {
				recv = p.Elem()
			}
			if named, ok := recv.(*types.Named); ok && named.Obj().Pkg() != nil {
				return named.Obj().Pkg().Path() + "." + named.Obj().Name() + "." + obj.Name()
			}
		}
	}
	return obj.Pkg().Path() + "." + obj.Name()
}

// controlledName returns the name of the field of a library type or the package variable of a library package that sel selects,
// both outside the data packages, and "" for everything else.
func controlledName(info *types.Info, sel *ast.SelectorExpr) string {
	if name := packageVarChain(info, sel); name != "" {
		return name
	}
	if s, ok := info.Selections[sel]; ok {
		v, isVar := s.Obj().(*types.Var)
		if s.Kind() != types.FieldVal || !isVar || v.Pkg() == nil || !isLibrary(v.Pkg().Path()) || isData(v.Pkg().Path()) {
			return ""
		}
		return fieldName(info, sel)
	}
	v, ok := info.Uses[sel.Sel].(*types.Var)
	if !ok || v.IsField() || v.Pkg() == nil || v.Parent() != v.Pkg().Scope() || !isLibrary(v.Pkg().Path()) || isData(v.Pkg().Path()) {
		return ""
	}
	return v.Pkg().Path() + "." + v.Name()
}

// packageVarChain follows sel down to a qualified package variable (pkg.Var.A.B) and returns "importpath.Var.A.B" when that
// variable belongs to a library package outside the data packages, even if the fields in the chain are data fields.
func packageVarChain(info *types.Info, sel ast.Expr) string {
	var names []string
	current := sel
	for {
		switch x := current.(type) {
		case *ast.ParenExpr:
			current = x.X
		case *ast.StarExpr:
			current = x.X
		case *ast.SelectorExpr:
			if id, ok := x.X.(*ast.Ident); ok {
				if _, isPackage := info.Uses[id].(*types.PkgName); isPackage {
					v, ok := info.Uses[x.Sel].(*types.Var)
					if !ok || v.IsField() || v.Pkg() == nil || v.Parent() != v.Pkg().Scope() || !isLibrary(v.Pkg().Path()) || isData(v.Pkg().Path()) {
						return ""
					}
					return strings.Join(append([]string{v.Pkg().Path() + "." + v.Name()}, names...), ".")
				}
			}
			names = append([]string{x.Sel.Name}, names...)
			current = x.X
		default:
			return ""
		}
	}
}

// fieldName returns "importpath.Type.Field" with Type the struct that declares the field (also through embedding).
func fieldName(info *types.Info, sel *ast.SelectorExpr) string {
	s := info.Selections[sel]
	current := s.Recv()
	path := s.Index()
	for step, index := range path {
		if p, ok := current.(*types.Pointer); ok {
			current = p.Elem()
		}
		named, _ := current.(*types.Named)
		st, ok := current.Underlying().(*types.Struct)
		if !ok {
			return ""
		}
		if step == len(path)-1 {
			if named == nil || named.Obj().Pkg() == nil {
				return ""
			}
			return named.Obj().Pkg().Path() + "." + named.Obj().Name() + "." + sel.Sel.Name
		}
		current = st.Field(index).Type()
	}
	return ""
}

func isLibrary(path string) bool { return hasPrefixPath(LibraryPrefixes, path) }

func isData(path string) bool { return hasPrefixPath(DataPackages, path) }

func hasPrefixPath(prefixes []string, path string) bool {
	for _, p := range prefixes {
		if path == p || strings.HasPrefix(path, p+"/") {
			return true
		}
	}
	return false
}

// DataClosureFindings loads the data packages (each with its subtree) from dir for every target and returns every import of a
// network package in their closure, plus the importers whose import of net was excused by TypeOnlyNetImporters. Only the caller
// that checks all four targets can tell a stale excuse from one its platform does not reach.
func DataClosureFindings(dir string, opt Options, dataPackages []string) ([]string, map[string]bool, error) {
	if len(dataPackages) == 0 {
		return nil, nil, fmt.Errorf("no data package given")
	}
	var patterns []string
	for _, p := range dataPackages {
		patterns = append(patterns, p+"/...")
	}
	forbidden := map[string]bool{}
	for _, p := range NetworkPackages {
		forbidden[p] = true
	}
	excused := map[string]bool{}
	var out []string
	for _, tg := range opt.Targets {
		cfg := &packages.Config{Dir: dir, Env: env(opt, tg), Mode: packages.NeedName | packages.NeedImports | packages.NeedDeps}
		pkgs, err := packages.Load(cfg, patterns...)
		if err != nil {
			return nil, nil, err
		}
		if len(pkgs) == 0 {
			return nil, nil, fmt.Errorf("no data package loaded")
		}
		packages.Visit(pkgs, nil, func(p *packages.Package) {
			for _, e := range p.Errors {
				out = append(out, fmt.Sprintf("%s (%s/%s): %v", p.PkgPath, tg.GOOS, tg.GOARCH, e))
			}
			for path := range p.Imports {
				switch {
				case !forbidden[path]:
				case path == netPackage && TypeOnlyNetImporters[p.PkgPath] != "":
					excused[p.PkgPath] = true
				default:
					out = append(out, fmt.Sprintf("data package closure: %s imports %s (%s/%s)", p.PkgPath, path, tg.GOOS, tg.GOARCH))
				}
			}
		})
	}
	sort.Strings(out)
	return slices.Compact(out), excused, nil
}

// ImportFindings compares the imports found with the closed list named listName, in both directions.
func ImportFindings(listName string, allowed, actual map[string][]string) []string {
	var out []string
	for pkg, imports := range actual {
		list, known := allowed[pkg]
		if !known {
			out = append(out, pkg+": package is not in "+listName)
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

// Imports returns the imports of the non-test files of the packages matched by patterns (relative to dir), per package
// ("core/session", own imports written "./core/contract"), as the union over the targets of opt.
func Imports(dir string, opt Options, patterns ...string) (map[string][]string, error) {
	if len(patterns) == 0 {
		return nil, fmt.Errorf("no pattern given for %s", dir)
	}
	out := map[string][]string{}
	for _, tg := range opt.Targets {
		cfg := &packages.Config{Dir: dir, Env: env(opt, tg), Mode: packages.NeedName | packages.NeedImports}
		pkgs, err := packages.Load(cfg, patterns...)
		if err != nil {
			return nil, err
		}
		if len(pkgs) == 0 {
			return nil, fmt.Errorf("no package matched %v", patterns)
		}
		for _, pkg := range pkgs {
			for _, e := range pkg.Errors {
				return nil, fmt.Errorf("%s (%s/%s): %v", pkg.PkgPath, tg.GOOS, tg.GOARCH, e)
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
	return out, nil
}
