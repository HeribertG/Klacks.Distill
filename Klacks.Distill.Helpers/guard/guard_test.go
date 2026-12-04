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

	"golang.org/x/mod/modfile"
	"golang.org/x/tools/go/packages"
)

var forbiddenImports = map[string]bool{"reflect": true, "unsafe": true, "plugin": true}
var forbiddenFileCalls = map[string]bool{"os.Create": true, "os.WriteFile": true, "os.OpenFile": true, "os.CreateTemp": true, "os.MkdirTemp": true, "os/exec.Command": true, "os/exec.CommandContext": true, "os.StartProcess": true}

type target struct{ goos, goarch string }

var targets = []target{{"windows", "arm64"}, {"windows", "amd64"}, {"linux", "amd64"}, {"linux", "arm64"}}

// Findings walks the helper packages matched by patterns (relative to dir) for every target platform and returns every violation as text.
func Findings(t *testing.T, dir string, patterns ...string) []string {
	t.Helper()
	absDir, err := filepath.Abs(dir)
	if err != nil {
		t.Fatal(err)
	}
	seen := map[string]bool{}
	var out []string
	for _, tg := range targets {
		cfg := &packages.Config{
			Dir:  absDir,
			Env:  append(os.Environ(), "GOOS="+tg.goos, "GOARCH="+tg.goarch, "CGO_ENABLED=0", "GOFLAGS=-mod=readonly"),
			Mode: packages.NeedName | packages.NeedFiles | packages.NeedSyntax | packages.NeedTypes | packages.NeedTypesInfo | packages.NeedImports,
		}
		pkgs, err := packages.Load(cfg, patterns...)
		if err != nil {
			t.Fatal(err)
		}
		if len(pkgs) == 0 {
			t.Fatalf("no package matched %v in %s", patterns, dir)
		}
		for _, pkg := range pkgs {
			for _, e := range pkg.Errors {
				t.Fatalf("%s (%s/%s): %v", pkg.PkgPath, tg.goos, tg.goarch, e)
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
	return out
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
			case *ast.AssignStmt:
				for i, lhs := range v.Lhs {
					sel, ok := lhs.(*ast.SelectorExpr)
					if !ok {
						continue
					}
					full := controlledName(info, sel)
					if full == "" {
						continue
					}
					want, ok := AllowedFields[full]
					if !ok || i >= len(v.Rhs) || types.ExprString(v.Rhs[i]) != want {
						report(v, "field "+full)
					}
				}
			case *ast.UnaryExpr:
				if sel, ok := v.X.(*ast.SelectorExpr); ok && v.Op == token.AND {
					if full := controlledName(info, sel); full != "" {
						report(v, "address of field "+full)
					}
				}
			case *ast.CompositeLit:
				checkCompositeLit(info, v, report)
			}
			return true
		})
	}
	return out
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
	case purpose == PurposeUnlink && enclosing != UnlinkOnlyIn:
		report(v, full+" outside "+UnlinkOnlyIn)
	case purpose == PurposeLink && enclosing != LinkOnlyIn:
		report(v, full+" outside "+LinkOnlyIn)
	case purpose == PurposeForget && enclosing != ForgetOnlyIn:
		report(v, full+" outside "+ForgetOnlyIn)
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
		if want, ok := AllowedFields[full]; !ok || types.ExprString(kv.Value) != want {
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
func packageVarChain(info *types.Info, sel *ast.SelectorExpr) string {
	var names []string
	var current ast.Expr = sel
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

func TestDataPackagesCannotReachTheNetwork(t *testing.T) {
	var patterns []string
	for _, p := range DataPackages {
		patterns = append(patterns, p+"/...")
	}
	forbidden := map[string]bool{}
	for _, p := range NetworkPackages {
		forbidden[p] = true
	}
	excused := map[string]bool{}
	for _, tg := range targets {
		cfg := &packages.Config{Dir: "..", Env: append(os.Environ(), "GOOS="+tg.goos, "GOARCH="+tg.goarch, "CGO_ENABLED=0"), Mode: packages.NeedName | packages.NeedImports | packages.NeedDeps}
		pkgs, err := packages.Load(cfg, patterns...)
		if err != nil {
			t.Fatal(err)
		}
		if len(pkgs) == 0 {
			t.Fatal("no data package loaded")
		}
		packages.Visit(pkgs, nil, func(p *packages.Package) {
			for _, e := range p.Errors {
				t.Errorf("%s (%s/%s): %v", p.PkgPath, tg.goos, tg.goarch, e)
			}
			for path := range p.Imports {
				switch {
				case !forbidden[path]:
				case path == netPackage && TypeOnlyNetImporters[p.PkgPath] != "":
					excused[p.PkgPath] = true
				default:
					t.Errorf("data package closure: %s imports %s (%s/%s)", p.PkgPath, path, tg.goos, tg.goarch)
				}
			}
		})
	}
	for importer := range TypeOnlyNetImporters {
		if !excused[importer] {
			t.Errorf("TypeOnlyNetImporters lists %s, which no longer imports net: remove the entry", importer)
		}
	}
}

func TestTheHelpersCallOnlyAllowListedFunctions(t *testing.T) {
	var patterns []string
	for _, p := range []string{"core", "wa", "cmd"} {
		if _, err := os.Stat(filepath.Join("..", p)); err == nil {
			patterns = append(patterns, "./"+p+"/...")
		}
	}
	if f := Findings(t, "..", patterns...); len(f) > 0 {
		t.Fatalf("guard findings:\n%s", strings.Join(f, "\n"))
	}
}

const samplePackage = "bad/good"

func usePlaces(t *testing.T, pkg, receiver string) {
	t.Helper()
	oldUnlink, oldLink, oldForget := UnlinkOnlyIn, LinkOnlyIn, ForgetOnlyIn
	prefix := pkg + "." + receiver + "."
	UnlinkOnlyIn, LinkOnlyIn, ForgetOnlyIn = prefix+"unlinkDevice", prefix+"linkDevice", prefix+"forgetDevice"
	t.Cleanup(func() { UnlinkOnlyIn, LinkOnlyIn, ForgetOnlyIn = oldUnlink, oldLink, oldForget })
}

func TestTheGuardCatchesTheBadSample(t *testing.T) {
	usePlaces(t, samplePackage, "Adapter")
	joined := strings.Join(Findings(t, "testdata/bad", "."), "\n")
	for _, want := range []string{
		"not allow-listed go.mau.fi/whatsmeow.Client.SendMessage",
		"not allow-listed go.mau.fi/whatsmeow.Client.MarkRead",
		"not allow-listed go.mau.fi/whatsmeow.Client.SendPresence",
		"not allow-listed go.mau.fi/whatsmeow.Client.ConnectContext",
		"not allow-listed go.mau.fi/whatsmeow.Client.SubscribePresence",
		"not allow-listed go.mau.fi/whatsmeow.Client.SetForceActiveDeliveryReceipts",
		"not allow-listed go.mau.fi/whatsmeow/store.ContactStore.PutPushName",
		"go.mau.fi/whatsmeow.Client.Logout outside bad/good.Adapter.unlinkDevice",
		"go.mau.fi/whatsmeow.Client.GetQRChannel outside bad/good.Adapter.linkDevice",
		"go.mau.fi/whatsmeow/store.Device.Delete outside bad/good.Adapter.forgetDevice",
		"field go.mau.fi/whatsmeow.Client.SynchronousAck",
		"field go.mau.fi/whatsmeow.Client.EnableAutoReconnect",
		"address of field go.mau.fi/whatsmeow.Client.EnableDecryptedEventBuffer",
		"field go.mau.fi/whatsmeow/store.DeviceProps",
		"not allow-listed go.mau.fi/whatsmeow/util/log.Stdout",
		"field go.mau.fi/whatsmeow/store.DeviceProps.RequireFullSync",
		"field go.mau.fi/whatsmeow/store.DeviceProps.HistorySyncConfig.StorageQuotaMb",
		"address of field go.mau.fi/whatsmeow/store.DeviceProps.Os",
		"field go.mau.fi/whatsmeow.KeepAliveIntervalMin",
		"address of field go.mau.fi/whatsmeow.RequestFromPhoneDelay",
		"import \"unsafe\"",
		"os.WriteFile",
		"dot import of go.mau.fi/whatsmeow",
	} {
		if !strings.Contains(joined, want) {
			t.Errorf("missing finding %q in:\n%s", want, joined)
		}
	}
}

func TestTheGuardAcceptsTheAllowedUses(t *testing.T) {
	usePlaces(t, samplePackage, "Adapter")
	if f := Findings(t, "testdata/bad", "./good"); len(f) > 0 {
		t.Fatalf("the allowed uses were refused:\n%s", strings.Join(f, "\n"))
	}
}

func TestAPlaceIsPackageAndReceiverNotJustAName(t *testing.T) {
	freeFunctions := []int{13, 15, 17}
	allowedReceiver := []int{21, 23, 25}
	otherReceiver := []int{29, 31, 33}
	cases := []struct {
		name, pkg     string
		refused, kept []int
	}{
		{"same names in another package", samplePackage, append(append(append([]int{}, freeFunctions...), allowedReceiver...), otherReceiver...), nil},
		{"same package: only the allowed receiver type passes", "bad/impostor", append(append([]int{}, freeFunctions...), otherReceiver...), allowedReceiver},
	}
	for _, c := range cases {
		usePlaces(t, c.pkg, "Adapter")
		got := map[int]bool{}
		for _, line := range Findings(t, "testdata/bad", "./impostor") {
			parts := strings.SplitN(line, ":", 3)
			n, err := strconv.Atoi(parts[1])
			if err != nil {
				t.Fatalf("finding without a line: %s", line)
			}
			got[n] = true
		}
		for _, n := range c.refused {
			if !got[n] {
				t.Errorf("%s: line %d must be refused", c.name, n)
			}
		}
		for _, n := range c.kept {
			if got[n] {
				t.Errorf("%s: line %d is the allowed place and must pass", c.name, n)
			}
		}
	}
}

func TestAFieldOfALibraryPackageVariableNeedsItsExactEntry(t *testing.T) {
	const key = "go.mau.fi/whatsmeow/store.DeviceProps.PlatformType"
	const value = "waCompanionReg.DeviceProps_CHROME.Enum()"
	if f := Findings(t, "testdata/bad", "./chain"); len(f) != 1 || !strings.Contains(f[0], "field "+key) {
		t.Fatalf("without an entry: %v", f)
	}
	AllowedFields[key] = "waCompanionReg.DeviceProps_FIREFOX.Enum()"
	t.Cleanup(func() { delete(AllowedFields, key) })
	if f := Findings(t, "testdata/bad", "./chain"); len(f) != 1 {
		t.Fatalf("with another value: %v", f)
	}
	AllowedFields[key] = value
	if f := Findings(t, "testdata/bad", "./chain"); len(f) != 0 {
		t.Fatalf("with the exact value: %v", f)
	}
}

func TestTheDeviceNameEntryAcceptsOnlyItsExactValue(t *testing.T) {
	const key = "go.mau.fi/whatsmeow/store.DeviceProps.Os"
	if AllowedFields[key] != "&name" {
		t.Fatalf("the device name is set from the start line's name only, as &name: %q", AllowedFields[key])
	}
	f := Findings(t, "testdata/bad", "./devname")
	if len(f) != 1 || !strings.Contains(f[0], "field "+key) || !strings.Contains(f[0], "devname.go:13") {
		t.Fatalf("only the second assignment (another value text) must be refused: %v", f)
	}
	for _, other := range []string{"PlatformType", "RequireFullSync", "Version", "HistorySyncConfig"} {
		if _, ok := AllowedFields["go.mau.fi/whatsmeow/store.DeviceProps."+other]; ok {
			t.Errorf("DeviceProps.%s is not needed for the device name and stays refused", other)
		}
	}
}

func TestKnownLimitInterfaceConversionIsNotCaught(t *testing.T) {
	for _, f := range Findings(t, "testdata/bad", ".") {
		if strings.HasPrefix(f, "limit.go:") {
			t.Fatalf("the documented limit no longer holds, update the package doc and the README: %s", f)
		}
	}
}

func TestNoReplaceOfALibraryModule(t *testing.T) {
	for _, path := range []string{filepath.Join("..", "go.mod"), filepath.Join("..", "signal", "go.mod")} {
		raw, err := os.ReadFile(path)
		if os.IsNotExist(err) {
			continue
		}
		mf, err := modfile.Parse(path, raw, nil)
		if err != nil {
			t.Fatal(err)
		}
		for _, r := range mf.Replace {
			if strings.HasPrefix(r.Old.Path, "go.mau.fi/") || strings.HasPrefix(r.Old.Path, "maunium.net/") {
				t.Errorf("%s replaces %s (decision 1: no fork)", path, r.Old.Path)
			}
		}
	}
	if _, err := os.Stat(filepath.Join("..", "vendor")); err == nil {
		t.Error("a vendor folder is a fork by another name")
	}
}
