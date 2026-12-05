// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package guard

import (
	"go/ast"
	"go/token"
	"go/types"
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
		return controlledName(info, v)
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
	named, ok := t.(*types.Named)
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

// libraryPackageVar returns "importpath.Var" when sel names a package variable of a library package outside the data packages
// whose copy shares state with it or calls into the library: a pointer, map, slice, channel or function. A copy of an interface
// value (dbutil.NoopLogger, error sentinels such as whatsmeow.ErrAlreadyConnected) cannot change the variable, and a method
// called on it is a library method the call guard checks; a basic or struct value is copied by value.
func libraryPackageVar(info *types.Info, sel *ast.SelectorExpr) string {
	id, ok := sel.X.(*ast.Ident)
	if !ok {
		return ""
	}
	if _, isPackage := info.Uses[id].(*types.PkgName); !isPackage {
		return ""
	}
	v, ok := info.Uses[sel.Sel].(*types.Var)
	if !ok || v.IsField() || v.Pkg() == nil || v.Parent() != v.Pkg().Scope() || !isLibrary(v.Pkg().Path()) || isData(v.Pkg().Path()) {
		return ""
	}
	switch v.Type().Underlying().(type) {
	case *types.Pointer, *types.Map, *types.Slice, *types.Chan, *types.Signature:
		return v.Pkg().Path() + "." + v.Name()
	}
	return ""
}

// checkPackageVarMethod reports a method called (or taken as a value) on a library package variable or on a value reached from
// one through fields: web.SignalHTTPClient.Get would send past the call guard, because Get belongs to net/http.
func checkPackageVarMethod(info *types.Info, sel *ast.SelectorExpr, report func(ast.Node, string)) {
	s, ok := info.Selections[sel]
	if !ok || (s.Kind() != types.MethodVal && s.Kind() != types.MethodExpr) {
		return
	}
	if name := packageVarChain(info, sel.X); name != "" {
		report(sel, "method "+sel.Sel.Name+" on library package variable "+name)
	}
}

// checkPackageVarCopies reports every use of a library package variable as a value of its own: copied into a local, passed,
// returned. Allowed are only a field selection on it (store.DeviceProps.Os), and the writes and address-ofs that the field checks
// report on their own. A copy would let the helper change the library's variable through the copy unseen
// (p := web.SignalHTTPClient; p.Transport = ...).
func checkPackageVarCopies(info *types.Info, decl ast.Decl, report func(ast.Node, string)) {
	var stack []ast.Node
	ast.Inspect(decl, func(n ast.Node) bool {
		if n == nil {
			stack = stack[:len(stack)-1]
			return true
		}
		if sel, ok := n.(*ast.SelectorExpr); ok {
			if name := libraryPackageVar(info, sel); name != "" && !selectedOrWritten(stack, sel) {
				report(sel, "copy of library package variable "+name)
			}
		}
		stack = append(stack, n)
		return true
	})
}

// selectedOrWritten tells whether the expression child, seen through parentheses and dereferences, is the operand of a selector,
// the target of an assignment, increment or range clause, or the operand of an address-of; parents is the path from the root.
func selectedOrWritten(parents []ast.Node, child ast.Expr) bool {
	var current ast.Node = child
	for i := len(parents) - 1; i >= 0; i-- {
		switch p := parents[i].(type) {
		case *ast.ParenExpr, *ast.StarExpr:
			current = p
			continue
		case *ast.SelectorExpr:
			return p.X == current
		case *ast.UnaryExpr:
			return p.Op == token.AND
		case *ast.IncDecStmt:
			return true
		case *ast.AssignStmt:
			for _, lhs := range p.Lhs {
				if lhs == current {
					return true
				}
			}
			return false
		case *ast.RangeStmt:
			return p.Key == current || p.Value == current
		case *ast.IndexExpr:
			if p.X != current {
				return false
			}
			current = p
			continue
		}
		return false
	}
	return false
}
