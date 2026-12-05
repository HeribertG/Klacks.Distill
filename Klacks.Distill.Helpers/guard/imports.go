// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package guard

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
		"./core/session", "./core/sqlitestore", "./sm/membuffer", "context", "database/sql",
		"go.mau.fi/mautrix-signal/pkg/signalmeow/store", "go.mau.fi/util/dbutil", "time",
	},
	"sm/membuffer": {"sync", "time"},
}
