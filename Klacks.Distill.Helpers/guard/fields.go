// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package guard

import (
	"go/ast"
	"go/token"
	"go/types"
	"slices"
)

// writtenName returns the name of the library field or package variable that e writes when it is the target of an assignment,
// an increment, a range clause or an address-of, through parentheses, dereferences and index expressions, or "a whole
// importpath.Type value" when e is a dereference of a library struct value; "" when e writes nothing the guard controls.
func writtenName(info *types.Info, e ast.Expr) string {
	if e == nil {
		return ""
	}
	switch v := ast.Unparen(e).(type) {
	case *ast.SelectorExpr:
		if name := controlledName(info, v); name != "" {
			return name
		}
		if s, ok := info.Selections[v]; ok && s.Kind() == types.FieldVal {
			if name, _ := libraryHeld(info, v.X); name != "" {
				return name + "." + v.Sel.Name
			}
		}
		return ""
	case *ast.StarExpr:
		if name := writtenName(info, v.X); name != "" {
			return name
		}
		return wholeLibraryValue(info.TypeOf(v))
	case *ast.IndexExpr:
		if name := writtenName(info, v.X); name != "" {
			return name + "[]"
		}
	}
	return ""
}

// wholeLibraryValue returns "a whole importpath.Type value" for a named type of a library package outside the data packages.
func wholeLibraryValue(t types.Type) string {
	named, ok := types.Unalias(t).(*types.Named)
	if !ok || named.Obj().Pkg() == nil || !isLibrary(named.Obj().Pkg().Path()) || isData(named.Obj().Pkg().Path()) {
		return ""
	}
	return "a whole " + named.Obj().Pkg().Path() + "." + named.Obj().Name() + " value"
}

// allowedValue tells whether rhs is the one value AllowedFields and AllowedFieldValues allow for the field full: the same text,
// the same static type and, for a constant rule, the same constant value (so a shadowed name such as a local "false" fails).
func allowedValue(info *types.Info, full string, rhs ast.Expr) bool {
	want, listed := AllowedFields[full]
	rule, ruled := AllowedFieldValues[full]
	if !listed || !ruled || types.ExprString(rhs) != want {
		return false
	}
	tv, ok := info.Types[rhs]
	if !ok || tv.Type == nil || types.TypeString(tv.Type, nil) != rule.Type {
		return false
	}
	if rule.Constant == "" {
		return true
	}
	return tv.Value != nil && tv.Value.ExactString() == rule.Constant
}

// BaseReadOnlyIn is the only place where a state-sharing value (the previous Transport, an interface) may be read from a library
// package variable chain: as the value of this keyed field ("importpath.Type.Field") in a composite literal of that type. The helper
// wraps the previous transport in its own filter (design E6); every other read of such a value is a finding. A variable so that
// the tests can point it at their sample type.
var BaseReadOnlyIn = map[string]bool{ownModule + "/sm/netfilter.Filter.Base": true}

// CallableLibraryFuncFields are the function-valued library fields ("importpath.Type.Field") the helper may call directly, as the
// function of a call expression; every other read of such a field (a copy, an argument, a return) stays a finding. AllowContinue
// only closes the channel the provisioning waits on after the scan (provisioning.go:365-375); re-read it on every bump.
var CallableLibraryFuncFields = map[string]bool{"go.mau.fi/mautrix-signal/pkg/signalmeow.ProvisioningResponse.AllowContinue": true}

// libraryHeld returns the name of the library field or package variable through which e is reached, seen through parentheses,
// dereferences, index expressions and field selections: the chain starts at a library package variable (pkgVar true), or one of
// its fields (also an embedded one on the way) is declared in a library struct outside the data packages. "" when e is not
// reached through the library's state.
func libraryHeld(info *types.Info, e ast.Expr) (name string, pkgVar bool) {
	current := e
	for {
		switch x := current.(type) {
		case *ast.ParenExpr:
			current = x.X
		case *ast.StarExpr:
			current = x.X
		case *ast.IndexExpr:
			current = x.X
		case *ast.SelectorExpr:
			if name := packageVarChain(info, x); name != "" {
				return name, true
			}
			s, ok := info.Selections[x]
			if !ok || s.Kind() != types.FieldVal {
				return "", false
			}
			if name := libraryStepOnPath(s.Recv(), s.Index(), len(s.Index())); name != "" {
				return name, false
			}
			current = x.X
		default:
			return "", false
		}
	}
}

// libraryStepOnPath walks the first steps of a selection's index path from recv and returns "importpath.Type.Field" for the last
// field on that part of the path that a library struct outside the data packages declares, or "".
func libraryStepOnPath(recv types.Type, path []int, steps int) string {
	found := ""
	current := recv
	for _, index := range path[:steps] {
		if p, ok := current.(*types.Pointer); ok {
			current = p.Elem()
		}
		st, ok := current.Underlying().(*types.Struct)
		if !ok {
			return found
		}
		if named, ok := types.Unalias(current).(*types.Named); ok && named.Obj().Pkg() != nil {
			path := named.Obj().Pkg().Path()
			if isLibrary(path) && !isData(path) {
				found = path + "." + named.Obj().Name() + "." + st.Field(index).Name()
			}
		}
		current = st.Field(index).Type()
	}
	return found
}

// checkLibraryHeld reports what the call and field checks cannot follow once a value is reached through the library's state, a
// library package variable chain (web.SignalHTTPClient.Transport) or a field of a library struct (cli.GRPC.AuthConn,
// cli.WebSocketHeaders):
//   - a method called or taken as a value on it: on a package variable chain every method, on a field chain a method of a
//     package outside the library (grpc.ClientConn.Invoke, http.Header.Set), except a value-receiver method of a value that shares
//     no state (uuid.UUID.String) and the Error method of an error; library methods are the call guard's;
//   - a read of it as a value of its own (copied into a local, passed, returned, ranged over) when the value shares state (a
//     pointer, map, slice, channel, function or interface, also inside a struct or array) and it is not a library struct or
//     library-only interface (libraryTyped; refused: http.Header, *grpc.ClientConn, http.RoundTripper, a data package's
//     pointer); allowed are a further selection, the writes and address-ofs the field checks report, a comparison with
//     == or !=, len and cap, an assignment to _, an error value, on a package variable chain the value of the field BaseReadOnlyIn names,
//     and the call of a field CallableLibraryFuncFields names;
//   - a type assertion on it;
//   - a copy of a whole library value that shares state through a dereference (st := *cli).
func checkLibraryHeld(info *types.Info, decl ast.Decl, report func(ast.Node, string)) {
	var stack []ast.Node
	ast.Inspect(decl, func(n ast.Node) bool {
		if n == nil {
			stack = stack[:len(stack)-1]
			return true
		}
		switch v := n.(type) {
		case *ast.SelectorExpr:
			checkHeldSelector(info, v, stack, report)
		case *ast.TypeAssertExpr:
			if name, pkgVar := libraryHeld(info, v.X); name != "" {
				report(v, "type assertion on "+heldLabel(pkgVar)+" "+name)
			}
		case *ast.StarExpr:
			if tv, ok := info.Types[v]; ok && tv.IsType() {
				break
			}
			if name, _ := libraryHeld(info, v.X); name != "" {
				break
			}
			t := info.TypeOf(v)
			if whole := wholeLibraryValue(t); whole != "" && sharesStateDeep(t, map[types.Type]bool{}) && readAsOwnValue(info, stack, v) {
				report(v, "copy of "+whole)
			}
		}
		stack = append(stack, n)
		return true
	})
}

func heldLabel(pkgVar bool) string {
	if pkgVar {
		return "library package variable"
	}
	return "library field"
}

func checkHeldSelector(info *types.Info, v *ast.SelectorExpr, stack []ast.Node, report func(ast.Node, string)) {
	s, ok := info.Selections[v]
	if ok && s.Kind() == types.MethodExpr {
		return
	}
	if ok && s.Kind() == types.MethodVal {
		if name := packageVarChain(info, v.X); name != "" {
			report(v, "method "+v.Sel.Name+" on library package variable "+name)
			return
		}
		name, _ := libraryHeld(info, v.X)
		if name == "" {
			name = libraryStepOnPath(s.Recv(), s.Index(), len(s.Index())-1)
		}
		if name == "" || s.Obj().Pkg() == nil || isLibrary(s.Obj().Pkg().Path()) || harmlessMethod(s) {
			return
		}
		report(v, "method "+v.Sel.Name+" on library field "+name)
		return
	}
	name, pkgVar := libraryHeld(info, v)
	if name == "" {
		return
	}
	outer, parent := climb(stack, v)
	t := info.TypeOf(outer)
	if !sharesStateDeep(t, map[types.Type]bool{}) || isErrorType(t) || libraryTyped(t) || !readAsOwnValueFrom(info, outer, parent) {
		return
	}
	if pkgVar && baseValueOfFilter(info, outer, stack) {
		return
	}
	if call, ok := parent.(*ast.CallExpr); ok && call.Fun == outer && !pkgVar && CallableLibraryFuncFields[name] {
		return
	}
	report(v, "copy of "+heldLabel(pkgVar)+" "+name)
}

// climb returns the outermost expression that still denotes the place child selects (through parentheses, dereferences and
// index expressions on it) and the node above it; parents is the path from the root to child's parent.
func climb(parents []ast.Node, child ast.Expr) (ast.Expr, ast.Node) {
	current := child
	for i := len(parents) - 1; i >= 0; i-- {
		switch p := parents[i].(type) {
		case *ast.ParenExpr:
			current = p
			continue
		case *ast.StarExpr:
			current = p
			continue
		case *ast.IndexExpr:
			if p.X == current {
				current = p
				continue
			}
		}
		return current, parents[i]
	}
	return current, nil
}

// readAsOwnValue tells whether the expression child is read as a value of its own (see readAsOwnValueFrom).
func readAsOwnValue(info *types.Info, parents []ast.Node, child ast.Expr) bool {
	outer, parent := climb(parents, child)
	return readAsOwnValueFrom(info, outer, parent)
}

// readAsOwnValueFrom tells whether outer, below parent, is read as a value of its own rather than selected further, written
// (assignment target, increment, range clause, address-of: the field checks report those), compared with == or !=, given to len
// or cap, assigned to the blank identifier, or asserted (the type assertion is its own finding).
func readAsOwnValueFrom(info *types.Info, outer ast.Expr, parent ast.Node) bool {
	switch p := parent.(type) {
	case *ast.SelectorExpr:
		return p.X != outer
	case *ast.UnaryExpr:
		return p.Op != token.AND
	case *ast.IncDecStmt:
		return false
	case *ast.AssignStmt:
		if slices.Contains(p.Lhs, outer) {
			return false
		}
		if i := slices.Index(p.Rhs, outer); i >= 0 && len(p.Lhs) == len(p.Rhs) {
			if id, ok := p.Lhs[i].(*ast.Ident); ok && id.Name == "_" {
				return false
			}
		}
		return true
	case *ast.RangeStmt:
		return p.Key != outer && p.Value != outer
	case *ast.BinaryExpr:
		return p.Op != token.EQL && p.Op != token.NEQ
	case *ast.TypeAssertExpr:
		return p.X != outer
	case *ast.CallExpr:
		if id, ok := ast.Unparen(p.Fun).(*ast.Ident); ok {
			if b, isBuiltin := info.Uses[id].(*types.Builtin); isBuiltin && (b.Name() == "len" || b.Name() == "cap") {
				return false
			}
		}
	}
	return true
}

// baseValueOfFilter tells whether outer is the whole value of a keyed field that BaseReadOnlyIn names, in a composite literal of
// that field's struct type; parents is the path from the root to the parent of the selector that outer encloses.
func baseValueOfFilter(info *types.Info, outer ast.Expr, parents []ast.Node) bool {
	for i := len(parents) - 1; i >= 1; i-- {
		kv, ok := parents[i].(*ast.KeyValueExpr)
		if !ok {
			continue
		}
		lit, isLit := parents[i-1].(*ast.CompositeLit)
		key, keyed := kv.Key.(*ast.Ident)
		if kv.Value != outer || !isLit || !keyed {
			return false
		}
		named, ok := types.Unalias(info.TypeOf(lit)).(*types.Named)
		if !ok || named.Obj().Pkg() == nil {
			return false
		}
		return BaseReadOnlyIn[named.Obj().Pkg().Path()+"."+named.Obj().Name()+"."+key.Name]
	}
	return false
}

// sharesStateDeep tells whether a copy of a value of type t still reaches the original's state or code: a pointer, map, slice,
// channel, function or interface, also as a field of a struct or the element of an array. time.Time counts as plain data (its
// location pointer is never changed through a copy).
func sharesStateDeep(t types.Type, seen map[types.Type]bool) bool {
	if t == nil || seen[t] {
		return false
	}
	seen[t] = true
	if named, ok := types.Unalias(t).(*types.Named); ok && named.Obj().Pkg() != nil && named.Obj().Pkg().Path() == "time" && named.Obj().Name() == "Time" {
		return false
	}
	switch u := t.Underlying().(type) {
	case *types.Pointer, *types.Map, *types.Slice, *types.Chan, *types.Signature, *types.Interface:
		return true
	case *types.Struct:
		for i := range u.NumFields() {
			if sharesStateDeep(u.Field(i).Type(), seen) {
				return true
			}
		}
	case *types.Array:
		return sharesStateDeep(u.Elem(), seen)
	}
	return false
}

// libraryTyped tells whether a copy of a value of type t stays under the guard wherever it goes: a struct type of a library
// package outside the data packages (or a pointer to one), whose fields are checked by the type that declares them and whose
// methods, also promoted ones, are the call guard's, or such a library interface whose methods are all declared in the library
// (dbutil.NoopLogger passed to store.NewStore, cli.Store passed on). A library map, slice, channel or function type, and a library
// interface that embeds a foreign method (io.Writer), are not: indexing or calling a local copy has no check of its own.
func libraryTyped(t types.Type) bool {
	if p, ok := t.(*types.Pointer); ok {
		t = p.Elem()
	}
	named, ok := types.Unalias(t).(*types.Named)
	if !ok || named.Obj().Pkg() == nil {
		return false
	}
	path := named.Obj().Pkg().Path()
	if !isLibrary(path) || isData(path) {
		return false
	}
	switch u := named.Underlying().(type) {
	case *types.Struct:
		return true
	case *types.Interface:
		for m := range u.Methods() {
			if m.Pkg() == nil || !isLibrary(m.Pkg().Path()) || isData(m.Pkg().Path()) {
				return false
			}
		}
		return true
	}
	return false
}

func isErrorType(t types.Type) bool {
	return t != nil && types.Identical(t, types.Universe.Lookup("error").Type())
}

// harmlessMethod tells whether the selected method works on a copy that shares nothing: a value receiver of a type that shares no
// state, or the Error method of an error.
func harmlessMethod(s *types.Selection) bool {
	if isErrorType(s.Recv()) && s.Obj().Name() == "Error" {
		return true
	}
	sig, ok := s.Obj().Type().(*types.Signature)
	if !ok || sig.Recv() == nil {
		return false
	}
	recv := sig.Recv().Type()
	if _, isPointer := recv.(*types.Pointer); isPointer {
		return false
	}
	if _, isInterface := recv.Underlying().(*types.Interface); isInterface {
		return false
	}
	return !sharesStateDeep(recv, map[types.Type]bool{})
}
