// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package guard

import (
	"slices"
	"sort"
	"strings"
)

// ownModule is the module path of the helpers; imports of it are written "./relative/path" in AllowedImports.
const ownModule = "github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers"

// AllowedImports is the closed list of imports of the non-test files of the helper's own packages (ScannedRoots), per
// package ("core/session"), for the union of windows/arm64, windows/amd64, linux/amd64 and linux/arm64. A new import fails
// TestTheImportsAreAClosedList until it is added here by a reviewed change, and an entry that no file imports any more fails the
// same test (shrink-only). This is what keeps a new network-capable or process-starting package out of the helper without a
// conscious decision: the call guard sees calls into the library, this list sees what else is pulled in.
var AllowedImports = map[string][]string{
	"cmd/distill-wa": {
		"./core/contract", "./core/lifetime", "./core/logsink", "./core/session", "./core/storefs", "./wa/adapter",
		"context", "io", "log", "log/slog", "os", "runtime/debug", "strings", "time",
	},
	"contract": {"embed"},
	"core/contract": {
		"encoding/base64", "encoding/json", "errors", "io", "regexp", "strconv", "strings", "sync", "time", "unicode/utf8",
	},
	"core/contracttest": {
		"./contract", "bufio", "bytes", "encoding/json", "github.com/santhosh-tekuri/jsonschema/v6", "testing",
	},
	"core/fifolock":   {"context", "sync"},
	"core/ids":        {"crypto/hmac", "crypto/sha256", "encoding/base32"},
	"core/lifetime":   {"os", "syscall", "time"},
	"core/linereader": {"./core/contract", "bufio", "errors", "io"},
	"core/logsink": {
		"encoding/json", "fmt", "go.mau.fi/libsignal/logger", "go.mau.fi/whatsmeow/util/log", "io", "strings", "sync", "time",
	},
	"core/preview": {"strings"},
	"core/session": {
		"./core/contract", "./core/fifolock", "./core/linereader", "./core/logsink", "context", "errors", "io", "sync", "time",
	},
	"core/session/sessiontest": {
		"./core/contract", "./core/session", "bufio", "context", "encoding/json", "io", "sync", "testing", "time",
	},
	"core/sqlitestore": {
		"./core/session", "database/sql", "encoding/hex", "github.com/ncruces/go-sqlite3", "github.com/ncruces/go-sqlite3/driver",
		"github.com/ncruces/go-sqlite3/vfs/adiantum", "net/url", "strings",
	},
	"core/storefs": {
		"./core/session", "errors", "golang.org/x/sys/windows", "io/fs", "os", "path/filepath", "strings", "syscall",
	},
	"wa/adapter": {
		"./core/contract", "./core/fifolock", "./core/ids", "./core/logsink", "./core/preview", "./core/session",
		"./core/sqlitestore", "./wa/mapper", "context", "database/sql", "errors", "go.mau.fi/whatsmeow",
		"go.mau.fi/whatsmeow/proto/waE2E", "go.mau.fi/whatsmeow/store", "go.mau.fi/whatsmeow/store/sqlstore",
		"go.mau.fi/whatsmeow/types", "go.mau.fi/whatsmeow/types/events", "os", "runtime", "strings", "sync", "time",
	},
	"wa/mapper": {"./core/contract", "./core/ids", "./core/preview", "regexp", "time"},
}

// AllowedSignalImports is the closed list of imports of the non-test files of the Signal helper's own packages in ./sm (every
// package of the sm module except sm/guard and the build probe sm/cmd/sm-probe), per package ("sm/adapter"), for the platform of
// the runner that checks it (sm/guard, with cgo). Same rules as AllowedImports: a new import needs a reviewed entry, a stale entry
// fails. The task that creates a package of ./sm adds its entry here in the same change; sm/guard finds the package by itself.
var AllowedSignalImports = map[string][]string{
	"sm/adapter": {
		"./core/contract", "./core/fifolock", "./core/ids", "./core/logsink", "./core/preview", "./core/session",
		"./core/sqlitestore", "./sm/mapper", "./sm/membuffer", "./sm/netfilter", "./sm/zbridge", "context", "database/sql",
		"errors", "github.com/google/uuid", "github.com/rs/zerolog", "go.mau.fi/mautrix-signal/pkg/signalmeow",
		"go.mau.fi/mautrix-signal/pkg/signalmeow/events", "go.mau.fi/mautrix-signal/pkg/signalmeow/protobuf/signalpb",
		"go.mau.fi/mautrix-signal/pkg/signalmeow/store", "go.mau.fi/mautrix-signal/pkg/signalmeow/types",
		"go.mau.fi/mautrix-signal/pkg/signalmeow/web", "go.mau.fi/util/dbutil", "strings", "sync", "sync/atomic", "time",
	},
	"sm/cmd/distill-sm": {
		"./core/contract", "./core/lifetime", "./core/logsink", "./core/session", "./core/storefs", "./sm/adapter", "context",
		"github.com/rs/zerolog", "io", "log", "log/slog", "os", "runtime/debug", "strings", "time",
	},
	"sm/mapper":    {"./core/contract", "./core/ids", "./core/preview", "regexp", "strconv", "time"},
	"sm/membuffer": {"sync", "time"},
	"sm/netfilter": {"errors", "net/http", "strings"},
	"sm/zbridge":   {"./core/logsink", "encoding/json", "github.com/rs/zerolog", "strconv", "strings", "sync", "time"},
}

// ReflectiveImports are the packages that can write a value's fields without naming them (json.Unmarshal(b, cli) sets the
// client's exported fields); the call guard sees only the call, not the fields it writes.
var ReflectiveImports = []string{"encoding/json", "encoding/gob", "encoding/xml", "encoding/asn1", "reflect", "unsafe"}

// ReflectiveImportExcuses are the helper packages that may import a reflective package beside a library package outside the
// data packages, each with its reason; shrink-only (a stale excuse fails TestNoPackageImportsALibraryAndAReflectiveDecoder).
var ReflectiveImportExcuses = map[string]string{
	"core/logsink": "encoding/json marshals the sink's own line struct; the library imports are the logger interfaces it implements",
}

// ReflectiveImportFindings returns every package of lists (AllowedImports, AllowedSignalImports) that imports a library package
// outside the data packages together with a reflective package and has no excuse, and every excuse that matches no such package.
func ReflectiveImportFindings(lists []map[string][]string, excuses map[string]string) []string {
	var out []string
	matched := map[string]bool{}
	for _, list := range lists {
		for pkg, imports := range list {
			library := slices.ContainsFunc(imports, func(p string) bool { return isLibrary(p) && !isData(p) })
			var reflective []string
			for _, p := range imports {
				if slices.Contains(ReflectiveImports, p) {
					reflective = append(reflective, p)
				}
			}
			if !library || len(reflective) == 0 {
				continue
			}
			if excuses[pkg] != "" {
				matched[pkg] = true
				continue
			}
			out = append(out, pkg+": imports a library package and "+strings.Join(reflective, ", "))
		}
	}
	for pkg := range excuses {
		if !matched[pkg] {
			out = append(out, pkg+": stale entry in ReflectiveImportExcuses")
		}
	}
	sort.Strings(out)
	return out
}
