// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package guard_test

import (
	"fmt"
	"go/ast"
	"go/parser"
	"go/token"
	"io/fs"
	"os/exec"
	"path/filepath"
	"slices"
	"strings"
	"testing"
)

const (
	performProvisioning = "PerformProvisioning"
	// allowBackupArg is the index of PerformProvisioning's allowBackup parameter (provisioning.go, signalmeow febc9a6).
	allowBackupArg     = 3
	provisioningArgs   = 4
	falseIdent         = "false"
	adapterLinkFile    = "adapter/link.go"
	helperCommand      = "./cmd/distill-sm"
	signalmeowPackage  = "go.mau.fi/mautrix-signal/pkg/signalmeow"
	badProvisioningSrc = `package bad

import "go.mau.fi/mautrix-signal/pkg/signalmeow"

var backup = false

func a() { signalmeow.PerformProvisioning(nil, nil, "x", true) }
func b() { signalmeow.PerformProvisioning(nil, nil, "x", backup) }
func c() { signalmeow.PerformProvisioning(nil, nil, "x", !false) }
func d() { false := true; signalmeow.PerformProvisioning(nil, nil, "x", false) }
func e() { signalmeow.PerformProvisioning(nil, nil, "x") }
`
)

// forbiddenDatabaseModules are SQL drivers that must never be linked into the helper: the store is the encrypted ncruces SQLite.
var forbiddenDatabaseModules = []string{"github.com/mattn/go-sqlite3", "github.com/lib/pq", "github.com/jackc/pgx"}

// provisioningFindings returns one finding per PerformProvisioning call whose allowBackup argument is not the predeclared false,
// one per redeclaration of false, and the files with a call.
func provisioningFindings(fset *token.FileSet, files map[string]*ast.File) ([]string, []string) {
	var findings, calls []string
	for name, f := range files {
		ast.Inspect(f, func(n ast.Node) bool {
			switch v := n.(type) {
			case *ast.Ident:
				if v.Name == falseIdent && v.Obj != nil {
					findings = append(findings, fmt.Sprintf("%s: false is redeclared", fset.Position(v.Pos())))
				}
			case *ast.CallExpr:
				sel, ok := v.Fun.(*ast.SelectorExpr)
				if !ok || sel.Sel.Name != performProvisioning {
					return true
				}
				calls = append(calls, name)
				if len(v.Args) != provisioningArgs {
					findings = append(findings, fmt.Sprintf("%s: %d arguments", fset.Position(v.Pos()), len(v.Args)))
					return true
				}
				if id, ok := v.Args[allowBackupArg].(*ast.Ident); !ok || id.Name != falseIdent || id.Obj != nil {
					findings = append(findings, fmt.Sprintf("%s: allowBackup is not the constant false", fset.Position(v.Pos())))
				}
			}
			return true
		})
	}
	slices.Sort(findings)
	slices.Sort(calls)
	return findings, calls
}

// helperSources parses every non-test Go file of the sm module outside testdata.
func helperSources(t *testing.T) (*token.FileSet, map[string]*ast.File) {
	t.Helper()
	fset := token.NewFileSet()
	files := map[string]*ast.File{}
	err := filepath.WalkDir("..", func(path string, d fs.DirEntry, err error) error {
		if err != nil {
			return err
		}
		if d.IsDir() && d.Name() == "testdata" {
			return filepath.SkipDir
		}
		if d.IsDir() || !strings.HasSuffix(path, ".go") || strings.HasSuffix(path, "_test.go") {
			return nil
		}
		f, err := parser.ParseFile(fset, path, nil, 0)
		if err != nil {
			return err
		}
		rel, err := filepath.Rel("..", path)
		if err != nil {
			return err
		}
		files[filepath.ToSlash(rel)] = f
		return nil
	})
	if err != nil {
		t.Fatal(err)
	}
	return fset, files
}

// TestProvisioningNeverAllowsABackupTransfer keeps the link from offering the phone a message history transfer (L3): the fourth
// argument of every PerformProvisioning call is the literal predeclared false.
func TestProvisioningNeverAllowsABackupTransfer(t *testing.T) {
	fset, files := helperSources(t)
	findings, calls := provisioningFindings(fset, files)
	for _, f := range findings {
		t.Error(f)
	}
	if !slices.Contains(calls, adapterLinkFile) {
		t.Fatalf("no %s call in %s (calls in %v): the test checks nothing", performProvisioning, adapterLinkFile, calls)
	}
}

func TestTheProvisioningCheckCatchesTheBadSample(t *testing.T) {
	fset := token.NewFileSet()
	f, err := parser.ParseFile(fset, "bad.go", badProvisioningSrc, 0)
	if err != nil {
		t.Fatal(err)
	}
	findings, _ := provisioningFindings(fset, map[string]*ast.File{"bad.go": f})
	want := []string{
		"bad.go:10:12: false is redeclared",
		"bad.go:10:27: allowBackup is not the constant false",
		"bad.go:10:73: false is redeclared",
		"bad.go:11:12: 3 arguments",
		"bad.go:7:12: allowBackup is not the constant false",
		"bad.go:8:12: allowBackup is not the constant false",
		"bad.go:9:12: allowBackup is not the constant false",
	}
	if !slices.Equal(findings, want) {
		t.Fatalf("findings\n%s\nwant\n%s", strings.Join(findings, "\n"), strings.Join(want, "\n"))
	}
}

// TestTheHelperLinksNoOtherSQLDriver lists the helper's dependencies for the runner's platform (L4): no cgo SQLite and no
// PostgreSQL driver may come in through the library or its modules.
func TestTheHelperLinksNoOtherSQLDriver(t *testing.T) {
	cmd := exec.Command("go", "list", "-deps", helperCommand)
	cmd.Dir = ".."
	out, err := cmd.Output()
	if err != nil {
		t.Fatalf("go list -deps %s: %v", helperCommand, err)
	}
	deps := strings.Fields(string(out))
	if !slices.Contains(deps, signalmeowPackage) {
		t.Fatalf("%s is not among the %d dependencies: the listing is wrong", signalmeowPackage, len(deps))
	}
	for _, dep := range deps {
		for _, mod := range forbiddenDatabaseModules {
			if dep == mod || strings.HasPrefix(dep, mod+"/") {
				t.Errorf("the helper depends on %s", dep)
			}
		}
	}
}
