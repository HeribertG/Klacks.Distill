// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Package guard proves at build time that the helpers call only allow-listed library functions (design D15).
//
// What the guard checks: the helper's own call sites in the typed syntax trees of ./core, ./wa and ./cmd, once for each of
// windows/arm64, windows/amd64, linux/amd64 and linux/arm64, and of the Signal helper's packages in ./sm (its own module, see
// sm/guard), there with cgo and only for the platform of the runner that builds it (Scan with Options.CGO). Every exported
// function or method of a library package outside DataPackages must be in Allowed, and link, unlink and forget functions only
// inside one of the functions (package and receiver type count) named by LinkOnlyIn, UnlinkOnlyIn and ForgetOnlyIn. Assignments,
// address-of and keyed literals of library fields and package variables must match AllowedFields exactly; a chain that starts at
// a library package variable (store.DeviceProps.X.Y) needs the entry "importpath.Var.X.Y" even when the fields in the chain are
// data. reflect, unsafe, plugin, go:linkname, dot imports of a library, os.Create and the other file writers, os/exec and
// os.StartProcess are refused outright. Beside the call guard, separate tests keep the surface closed: the closed list of imports
// (AllowedImports, AllowedSignalImports), the exact list of the helper's own interfaces and the proof that no library type
// satisfies one of them (OwnInterfaces, root module only so far), no cgo and no assembly or C files in the tree, and no replace of
// a library module or vendor folder.
//
// What the guard cannot see (the first is asserted by TestKnownLimitInterfaceConversionIsNotCaught for the call guard alone and
// narrowed by the interface test; the limits are repeated in the README): a call through an interface value that the library
// type satisfies without any own interface (for example an interface of the standard library, or one of a package that is not
// the helper's), through a function value that holds a library method (a method stored in a struct field and called elsewhere),
// a library package variable copied into a local one and changed through the copy (p := store.DeviceProps; p.X = ...), and
// everything the library does internally or by itself, such as receipts, retry requests, peer messages, the active signal,
// pre-key uploads, the unified session report and app-state fetches. Code reached through cgo is not scanned: the helper's own
// tree has no cgo (a test keeps it that way), and the C and Rust code under the Signal library (libsignalgo, libsignal_ffi) is
// library code like any other. The Signal helper is type-checked for the runner's own platform only, so code behind a build
// constraint of another platform is seen only on that platform's runner. The supervised run (R6) and, if it is built, the runtime
// tripwire cover the library's own sends.
package guard

import "slices"

// Purpose names one reason a library function may be used.
type Purpose string

const (
	PurposeStart  Purpose = "start"
	PurposeLink   Purpose = "link"
	PurposeRead   Purpose = "read"
	PurposeUnlink Purpose = "unlink"
	PurposeForget Purpose = "forget"
)

// LibraryPrefixes are the module paths whose exported functions, methods and fields the guard controls.
//
// go.mau.fi/libsignal (the pure-Go Signal protocol under whatsmeow) and go.mau.fi/util (helpers of the same maintainers) are
// covered too, although they cannot send by themselves: a new import of either must be a conscious entry, and
// TestEveryMauModuleOfGoModIsALibraryPrefix fails for a new module of go.mau.fi/ or maunium.net/ in go.mod that no prefix covers.
// go.mau.fi/mautrix-signal is covered as a whole: beside signalmeow and libsignalgo it holds the Matrix bridge, and none of it may
// be called unlisted (sm/guard runs the same go.mod check on sm/go.mod).
var LibraryPrefixes = []string{
	"go.mau.fi/whatsmeow", "go.mau.fi/libsignal", "go.mau.fi/util",
	"go.mau.fi/mautrix-signal",
}

// Allowed maps "importpath.Receiver.Name" or "importpath.Name" to its purpose. Task 16 and S1b add the read entries they verify.
var Allowed = map[string]Purpose{
	"go.mau.fi/whatsmeow.NewClient":                               PurposeStart,
	"go.mau.fi/whatsmeow.Client.Connect":                          PurposeStart,
	"go.mau.fi/whatsmeow.Client.Disconnect":                       PurposeStart,
	"go.mau.fi/whatsmeow.Client.WaitForConnection":                PurposeUnlink,
	"go.mau.fi/whatsmeow.Client.AddEventHandlerWithSuccessStatus": PurposeStart,
	"go.mau.fi/whatsmeow.Client.IsConnected":                      PurposeStart,
	"go.mau.fi/whatsmeow.Client.IsLoggedIn":                       PurposeStart,
	"go.mau.fi/whatsmeow.Client.SetProxy":                         PurposeStart,
	"go.mau.fi/whatsmeow/store/sqlstore.NewWithDB":                PurposeStart,
	"go.mau.fi/whatsmeow/store/sqlstore.Container.Upgrade":        PurposeStart,
	"go.mau.fi/whatsmeow/store/sqlstore.Container.GetFirstDevice": PurposeStart,
	"go.mau.fi/whatsmeow.GetLatestVersion":                        PurposeStart,
	"go.mau.fi/whatsmeow/store.SetWAVersion":                      PurposeStart,
	"go.mau.fi/whatsmeow/store.SetOSInfo":                         PurposeStart,
	"go.mau.fi/libsignal/logger.Setup":                            PurposeStart,
	"go.mau.fi/whatsmeow/store.ContactStore.GetContact":           PurposeRead,
	"go.mau.fi/whatsmeow/store.LIDStore.GetLIDForPN":              PurposeRead,
	"go.mau.fi/whatsmeow/store.LIDStore.GetPNForLID":              PurposeRead,
	"go.mau.fi/whatsmeow/store.Device.GetJID":                     PurposeRead,
	"go.mau.fi/whatsmeow/store.Device.GetLID":                     PurposeRead,
	"go.mau.fi/whatsmeow.Client.GetGroupInfo":                     PurposeRead,
	"go.mau.fi/whatsmeow.Client.GetQRChannel":                     PurposeLink,
	"go.mau.fi/whatsmeow.Client.PairPhone":                        PurposeLink,
	"go.mau.fi/whatsmeow.Client.Logout":                           PurposeUnlink,
	"go.mau.fi/whatsmeow/store.Device.Delete":                     PurposeForget,

	"go.mau.fi/mautrix-signal/pkg/signalmeow.NewClient":                                   PurposeStart,
	"go.mau.fi/mautrix-signal/pkg/signalmeow.Client.StartReceiveLoops":                    PurposeStart,
	"go.mau.fi/mautrix-signal/pkg/signalmeow.Client.StopReceiveLoops":                     PurposeStart,
	"go.mau.fi/mautrix-signal/pkg/signalmeow.SetLogger":                                   PurposeStart,
	"go.mau.fi/mautrix-signal/pkg/signalmeow/store.NewStore":                              PurposeStart,
	"go.mau.fi/mautrix-signal/pkg/signalmeow/store.Container.Upgrade":                     PurposeStart,
	"go.mau.fi/mautrix-signal/pkg/signalmeow/store.Container.GetAllDevices":               PurposeStart,
	"go.mau.fi/mautrix-signal/pkg/signalmeow/store.Container.DeviceByACI":                 PurposeStart,
	"go.mau.fi/mautrix-signal/pkg/signalmeow/web.SignalWebsocket.PrimaryDeviceIdle":       PurposeStart,
	"go.mau.fi/util/dbutil.NewWithDB":                                                     PurposeStart,
	"go.mau.fi/mautrix-signal/pkg/signalmeow.PerformProvisioning":                         PurposeLink,
	"go.mau.fi/mautrix-signal/pkg/signalmeow/store.RecipientStore.LoadAndUpdateRecipient": PurposeRead,
	"go.mau.fi/mautrix-signal/pkg/signalmeow.Client.ContactByACI":                         PurposeRead,
	"go.mau.fi/mautrix-signal/pkg/signalmeow.Client.RetrieveGroupByID":                    PurposeRead,
	"go.mau.fi/mautrix-signal/pkg/signalmeow.Client.Unlink":                               PurposeUnlink,
	"go.mau.fi/mautrix-signal/pkg/signalmeow.Client.ClearKeysAndDisconnect":               PurposeForget,
	"go.mau.fi/mautrix-signal/pkg/signalmeow/store.Container.DeleteDevice":                PurposeForget,
}

// AllowedFields maps a library field the helper may assign to the only value text it may assign (gofmt'd expression).
var AllowedFields = map[string]string{
	"go.mau.fi/whatsmeow.Client.SynchronousAck":                     "true",
	"go.mau.fi/whatsmeow.Client.EnableDecryptedEventBuffer":         "false",
	"go.mau.fi/whatsmeow.Client.ManualHistorySyncDownload":          "true",
	"go.mau.fi/whatsmeow.Client.AutomaticMessageRerequestFromPhone": "false",
	"go.mau.fi/whatsmeow.Client.UnifiedSessionInterval":             "unifiedSessionInterval",
	"go.mau.fi/whatsmeow.Client.SendReportingTokens":                "false",
	"go.mau.fi/whatsmeow.Client.UseRetryMessageStore":               "false",
	"go.mau.fi/whatsmeow.Client.EnableAutoReconnect":                "false",
	"go.mau.fi/whatsmeow/store.DeviceProps.Os":                      "&name",

	"go.mau.fi/mautrix-signal/pkg/signalmeow.Client.SyncContactsOnConnect":         "false",
	"go.mau.fi/mautrix-signal/pkg/signalmeow/store.Device.EventBuffer":             "buffer",
	"go.mau.fi/mautrix-signal/pkg/signalmeow/web.SignalHTTPClient.Transport":       "filter",
	"go.mau.fi/mautrix-signal/pkg/signalmeow/web.SignalUploadHTTPClient.Transport": "filter",
}

// WhatsAppDataPackages are library packages of pure data (protobuf types, ids, events); their functions and methods are allowed
// without a list because TestDataPackagesCannotReachTheNetwork proves they cannot send. go.mau.fi/whatsmeow/util/log is
// not one of them: it cannot reach the network, but it can write to stdout (log.Stdout), which is the contract channel.
var WhatsAppDataPackages = []string{
	"go.mau.fi/whatsmeow/proto",
	"go.mau.fi/whatsmeow/types",
}

// SignalDataPackages are the data packages of the Signal library, proven by TestSignalDataPackagesCannotReachTheNetwork in
// sm/guard (the root module cannot load them: they need cgo through libsignalgo). The protobuf tree is not one of them as a
// whole: signalmeow/protobuf/rpc/... holds gRPC clients (google.golang.org/grpc); only protobuf/signalpb is listed.
var SignalDataPackages = []string{
	"go.mau.fi/mautrix-signal/pkg/signalmeow/events",
	"go.mau.fi/mautrix-signal/pkg/signalmeow/types",
	"go.mau.fi/mautrix-signal/pkg/signalmeow/protobuf/signalpb",
}

// DataPackages are the data packages of both libraries.
var DataPackages = slices.Concat(WhatsAppDataPackages, SignalDataPackages)

// NetworkPackages may not appear in the import closure of a data package.
var NetworkPackages = []string{
	"go.mau.fi/whatsmeow", "go.mau.fi/mautrix-signal/pkg/signalmeow", "go.mau.fi/mautrix-signal/pkg/signalmeow/web",
	"net", "net/http", "crypto/tls", "github.com/coder/websocket", "google.golang.org/grpc",
}

const netPackage = "net"

// TypeOnlyNetImporters are packages in the closure of a data package that import net without being able to send through it.
// Only the import of net is excused, and only for these exact packages; the entry list is shrink-only (a stale entry fails the
// test), and every other network package stays forbidden for them. Reasons, read in the module cache at the pinned versions:
//   - golang.org/x/sys/windows: net types in types_windows.go (Windows system call bindings), no dialing
//   - github.com/rs/zerolog and its internal/json: net.IP and net.IPNet field encoders, no dialing
//   - github.com/google/uuid: net.Interfaces to read a hardware address for version 1 ids, a local read
var TypeOnlyNetImporters = map[string]string{
	"golang.org/x/sys/windows":            "net types in the Windows system call bindings",
	"github.com/rs/zerolog":               "net.IP field encoders",
	"github.com/rs/zerolog/internal/json": "net.IP field encoders",
	"github.com/google/uuid":              "net.Interfaces for a hardware address",
}

// OwnInterfaces is the exact list of the interfaces the helper declares ("importpath.Name") in ./core, ./wa and ./cmd. The call
// guard cannot see a call through an interface value, so a library type that satisfied one of them could be passed in and called
// unseen; TestNoOwnInterfaceIsSatisfiedByALibraryType proves none does. A new interface (or an anonymous one) is a finding until
// it is listed here and passes that proof.
var OwnInterfaces = map[string]bool{
	ownModule + "/core/session.Adapter": true,
	ownModule + "/core/session.Events":  true,
	ownModule + "/wa/adapter.directory": true,
}

const (
	adapterType       = ownModule + "/wa/adapter.Adapter"
	signalAdapterType = ownModule + "/sm/adapter.Adapter"
)

// UnlinkOnlyIn are the functions allowed to call an unlink-purpose function, one per helper, as "importpath.Receiver.name"
// ("importpath.name" for a plain function): the package and the receiver type count, not the name alone. A variable so that the
// tests can point it at their sample code.
var UnlinkOnlyIn = map[string]bool{adapterType + ".unlinkDevice": true, signalAdapterType + ".unlinkDevice": true}

// ForgetOnlyIn are the functions allowed to delete the device from the local store (whatsmeow store.Device.Delete; signalmeow
// Client.ClearKeysAndDisconnect and store.Container.DeleteDevice). They write nothing to the network; it is what the library's
// logout does after its request, needed when an account must not stay stored.
var ForgetOnlyIn = map[string]bool{adapterType + ".forgetDevice": true, signalAdapterType + ".forgetDevice": true}

// LinkOnlyIn are the functions allowed to call link-purpose functions.
var LinkOnlyIn = map[string]bool{adapterType + ".linkDevice": true, signalAdapterType + ".linkDevice": true}

// RefusedSignal are the Signal library functions that send content, register, look up people, touch groups, media, transfers,
// storage or keys, or reconnect on their own; they must never be allow-listed (refused_test.go), and sm/guard proves each one is
// caught when the helper's code names it.
var RefusedSignal = []string{
	"go.mau.fi/mautrix-signal/pkg/signalmeow.Client.SendMessage",
	"go.mau.fi/mautrix-signal/pkg/signalmeow.Client.SendGroupMessage",
	"go.mau.fi/mautrix-signal/pkg/signalmeow.Client.SendGroupUpdate",
	"go.mau.fi/mautrix-signal/pkg/signalmeow.Client.SendContactSyncRequest",
	"go.mau.fi/mautrix-signal/pkg/signalmeow.Client.SendStorageMasterKeyRequest",
	"go.mau.fi/mautrix-signal/pkg/signalmeow.Client.ReportSpam",
	"go.mau.fi/mautrix-signal/pkg/signalmeow.Client.UpdateDeviceName",
	"go.mau.fi/mautrix-signal/pkg/signalmeow.Client.RegisterFCM",
	"go.mau.fi/mautrix-signal/pkg/signalmeow.Client.RegisterAPNs",
	"go.mau.fi/mautrix-signal/pkg/signalmeow.Client.RegisterCapabilities",
	"go.mau.fi/mautrix-signal/pkg/signalmeow.Client.LookupPhone",
	"go.mau.fi/mautrix-signal/pkg/signalmeow.Client.ResolveUsername",
	"go.mau.fi/mautrix-signal/pkg/signalmeow.Client.ResolveUsernameLink",
	"go.mau.fi/mautrix-signal/pkg/signalmeow.Client.ContactByE164",
	"go.mau.fi/mautrix-signal/pkg/signalmeow.Client.RetrieveProfileByID",
	"go.mau.fi/mautrix-signal/pkg/signalmeow.Client.FetchExpiringProfileKeyCredentialById",
	"go.mau.fi/mautrix-signal/pkg/signalmeow.Client.DownloadUserAvatar",
	"go.mau.fi/mautrix-signal/pkg/signalmeow.Client.GetGroupHistoryPage",
	"go.mau.fi/mautrix-signal/pkg/signalmeow.Client.UpdateGroup",
	"go.mau.fi/mautrix-signal/pkg/signalmeow.Client.CreateGroup",
	"go.mau.fi/mautrix-signal/pkg/signalmeow.Client.DownloadGroupAvatar",
	"go.mau.fi/mautrix-signal/pkg/signalmeow.Client.UploadGroupAvatar",
	"go.mau.fi/mautrix-signal/pkg/signalmeow.DownloadAttachmentWithPointer",
	"go.mau.fi/mautrix-signal/pkg/signalmeow.DownloadAttachment",
	"go.mau.fi/mautrix-signal/pkg/signalmeow.Client.UploadAttachment",
	"go.mau.fi/mautrix-signal/pkg/signalmeow.DownloadStickerPackManifest",
	"go.mau.fi/mautrix-signal/pkg/signalmeow.DownloadStickerPackItem",
	"go.mau.fi/mautrix-signal/pkg/signalmeow.Client.UploadStickerPack",
	"go.mau.fi/mautrix-signal/pkg/signalmeow.Client.WaitForTransfer",
	"go.mau.fi/mautrix-signal/pkg/signalmeow.Client.FetchAndProcessTransfer",
	"go.mau.fi/mautrix-signal/pkg/signalmeow.Client.QueueStorageSync",
	"go.mau.fi/mautrix-signal/pkg/signalmeow.Client.StorageSync",
	"go.mau.fi/mautrix-signal/pkg/signalmeow.Client.FetchStorage",
	"go.mau.fi/mautrix-signal/pkg/signalmeow.Client.RegisterAllPreKeys",
	"go.mau.fi/mautrix-signal/pkg/signalmeow.Client.RegisterPreKeys",
	"go.mau.fi/mautrix-signal/pkg/signalmeow.Client.CheckAndUploadNewPreKeys",
	"go.mau.fi/mautrix-signal/pkg/signalmeow.Client.FetchAndProcessPreKey",
	"go.mau.fi/mautrix-signal/pkg/signalmeow.Client.ForceReconnect",
	"go.mau.fi/mautrix-signal/pkg/signalmeow/web.SignalWebsocket.ForceReconnect",
	"go.mau.fi/mautrix-signal/pkg/signalmeow.Client.StartWebsockets",
	"go.mau.fi/mautrix-signal/pkg/signalmeow.TypingMessage",
	"go.mau.fi/mautrix-signal/pkg/signalmeow.DeliveredReceiptMessageForTimestamps",
	"go.mau.fi/mautrix-signal/pkg/signalmeow.ReadReceptMessageForTimestamps",
}
