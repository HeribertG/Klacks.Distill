// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package guard

import (
	"go/ast"
	"go/types"
	"sort"

	"golang.org/x/tools/refactor/satisfy"
)

// conversionFindings reports the ways a library method can be reached through an interface the call guard does not see:
//   - a value whose method set holds an exported method of a library package outside the data packages is converted (assigned,
//     passed, returned, put in a literal, sent, converted explicitly) to an interface that is not declared in a library package;
//     the assignability sites come from golang.org/x/tools/refactor/satisfy, which records only interfaces with methods;
//   - a type assertion or type switch case to an interface with methods that is not declared in a library package, from any value
//     (this closes the way through any, which satisfy does not record);
//   - a generic function or type instantiated with such a value's type for a type parameter whose constraint has methods.
//
// Calls through an interface declared in a library package are checked by the call guard itself (the method is a library one).
func conversionFindings(info *types.Info, decl ast.Decl, report func(ast.Node, string)) {
	for _, part := range conversionParts(decl) {
		var finder satisfy.Finder
		finder.Find(info, []*ast.File{{Decls: []ast.Decl{part}}})
		var pairs []satisfy.Constraint
		for c := range finder.Result {
			if _, isTypeParam := c.LHS.(*types.TypeParam); !isTypeParam && !libraryDeclared(c.LHS) && libraryMethod(c.RHS) != "" {
				pairs = append(pairs, c)
			}
		}
		sort.Slice(pairs, func(i, j int) bool { return pairText(pairs[i]) < pairText(pairs[j]) })
		for _, c := range pairs {
			report(firstOfType(info, part, c.RHS), "library value "+types.TypeString(c.RHS, nil)+" converted to "+types.TypeString(c.LHS, nil))
		}
	}
	ast.Inspect(decl, func(n ast.Node) bool {
		switch v := n.(type) {
		case *ast.TypeAssertExpr:
			if v.Type != nil {
				checkAssertTarget(info, v.Type, report)
			}
		case *ast.TypeSwitchStmt:
			for _, stmt := range v.Body.List {
				for _, e := range stmt.(*ast.CaseClause).List {
					checkAssertTarget(info, e, report)
				}
			}
		case *ast.Ident:
			checkInstance(info, v, report)
		}
		return true
	})
}

func checkAssertTarget(info *types.Info, e ast.Expr, report func(ast.Node, string)) {
	t := info.TypeOf(e)
	if t == nil || !types.IsInterface(t) || libraryDeclared(t) || dataDeclared(t) {
		return
	}
	if iface, ok := t.Underlying().(*types.Interface); ok && iface.NumMethods() > 0 {
		report(e, "type assertion to interface "+types.TypeString(t, nil))
	}
}

func checkInstance(info *types.Info, id *ast.Ident, report func(ast.Node, string)) {
	inst, ok := info.Instances[id]
	if !ok {
		return
	}
	var params *types.TypeParamList
	switch t := inst.Type.(type) {
	case *types.Signature:
		if obj, ok := info.Uses[id].(*types.Func); ok {
			if sig, ok := obj.Origin().Type().(*types.Signature); ok {
				params = sig.TypeParams()
			}
		}
	case *types.Named:
		params = t.Origin().TypeParams()
	}
	if params == nil {
		return
	}
	for i := 0; i < inst.TypeArgs.Len() && i < params.Len(); i++ {
		arg := inst.TypeArgs.At(i)
		if libraryMethod(arg) == "" {
			continue
		}
		if iface, ok := params.At(i).Constraint().Underlying().(*types.Interface); ok && iface.NumMethods() > 0 {
			report(id, "library type "+types.TypeString(arg, nil)+" as type argument of "+id.Name)
		}
	}
}

func pairText(c satisfy.Constraint) string {
	return types.TypeString(c.RHS, nil) + " " + types.TypeString(c.LHS, nil)
}

// conversionParts splits a function into one declaration per top-level statement (same name, so satisfy finds the signature
// for return statements), so that a conversion is reported at its statement; other declarations stay whole.
func conversionParts(decl ast.Decl) []ast.Decl {
	fd, ok := decl.(*ast.FuncDecl)
	if !ok || fd.Body == nil {
		return []ast.Decl{decl}
	}
	var out []ast.Decl
	for _, stmt := range fd.Body.List {
		out = append(out, &ast.FuncDecl{Recv: fd.Recv, Name: fd.Name, Type: fd.Type, Body: &ast.BlockStmt{List: []ast.Stmt{stmt}}})
	}
	return out
}

// libraryMethod returns the first exported method of a library package outside the data packages in the method set of t, as
// "importpath.Receiver.Name", or "".
func libraryMethod(t types.Type) string {
	ms := types.NewMethodSet(t)
	for i := 0; i < ms.Len(); i++ {
		fn := ms.At(i).Obj()
		if fn.Pkg() != nil && fn.Exported() && isLibrary(fn.Pkg().Path()) && !isData(fn.Pkg().Path()) {
			return qualified(fn)
		}
	}
	return ""
}

// libraryDeclared tells whether t is a named type of a library package outside the data packages (the call guard checks calls
// through those; it skips the data packages, so their interfaces count as foreign).
func libraryDeclared(t types.Type) bool {
	named, ok := types.Unalias(t).(*types.Named)
	return ok && named.Obj().Pkg() != nil && isLibrary(named.Obj().Pkg().Path()) && !isData(named.Obj().Pkg().Path())
}

// dataDeclared tells whether t is a named type of a data package: an event switch on events.PermanentDisconnect is a type
// assertion to a data interface, and the values that reach it are the library's own events.
func dataDeclared(t types.Type) bool {
	named, ok := types.Unalias(t).(*types.Named)
	return ok && named.Obj().Pkg() != nil && isData(named.Obj().Pkg().Path())
}

// firstOfType returns the first expression in decl whose type is t, the place a conversion of t is reported at, or decl itself.
func firstOfType(info *types.Info, decl ast.Decl, t types.Type) ast.Node {
	var found ast.Node
	ast.Inspect(decl, func(n ast.Node) bool {
		if found != nil {
			return false
		}
		if e, ok := n.(ast.Expr); ok {
			if tv, ok := info.Types[e]; ok && tv.IsValue() && types.Identical(tv.Type, t) {
				found = e
				return false
			}
		}
		return true
	})
	if found == nil {
		return decl
	}
	return found
}
