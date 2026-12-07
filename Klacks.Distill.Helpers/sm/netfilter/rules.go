// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package netfilter

import (
	"net/http"
	"strings"
)

// MatchMode tells how a Rule's Path is compared with the request path. The zero value is Exact.
type MatchMode int

const (
	// Exact requires the request path to equal Path byte for byte (no cleaning, a trailing slash counts).
	Exact MatchMode = iota
	// Prefix requires the request path to start with Path; every Prefix path ends in "/" so a look-alike sibling never matches.
	Prefix
)

// Rule allows one kind of request: the host (without port), the method and the path.
type Rule struct {
	Host   string
	Method string
	Path   string
	Match  MatchMode
}

func (r Rule) matches(host, method, path string) bool {
	if host != r.Host || method != r.Method {
		return false
	}
	if r.Match == Prefix {
		return strings.HasPrefix(path, r.Path)
	}
	return path == r.Path
}

// Hosts of the library (web/web.go:45-51), kept as own constants so this package imports no library package.
const (
	chatHost    = "chat.signal.org"
	storageHost = "storage.signal.org"
	cdn1Host    = "cdn.signal.org"
	cdn2Host    = "cdn2.signal.org"
	cdn3Host    = "cdn3.signal.org"
)

const (
	// websocketProvisioningPath is web.WebsocketProvisioningPath (web/signalwebsocket.go:46).
	websocketProvisioningPath = "/v1/websocket/provisioning/"
	// websocketPath is web.WebsocketPath (web/signalwebsocket.go:47).
	websocketPath = "/v1/websocket/"
	// attachmentsPath is the CDN download prefix /attachments/<id or key> (attachments.go:49-57, web/web.go:252).
	attachmentsPath = "/attachments/"
)

// ChatSocketPath and ProvisioningSocketPath are the handshake paths of the chat sockets and the provisioning socket, for
// Filter.OnStatus callers.
const (
	ChatSocketPath         = websocketPath
	ProvisioningSocketPath = websocketProvisioningPath
)

// chatRules is the allow-list for web.SignalHTTPClient (WS handshakes and web.SendHTTPRequest / web.GetAttachment).
var chatRules = []Rule{
	// provisioning socket, PerformProvisioning (provisioning.go:102-106)
	{chatHost, http.MethodGet, websocketProvisioningPath, Exact},
	// authed and unauthed chat sockets (web/signalwebsocket.go:274-279,304; client.go:131,146) and the link-confirm socket
	// (provisioning.go:440-444); same URL, the authed one with userinfo
	{chatHost, http.MethodGet, websocketPath, Exact},
	// storage manifest (storageservice.go:303)
	{storageHost, http.MethodGet, "/v1/storage/manifest", Exact},
	// storage manifest newer than a version, /v1/storage/manifest/version/<n> (storageservice.go:304-305)
	{storageHost, http.MethodGet, "/v1/storage/manifest/version/", Prefix},
	// storage records, a read despite the verb (storageservice.go:415)
	{storageHost, http.MethodPut, "/v1/storage/read", Exact},
	// group read, fetchGroupWithMasterKey (groups.go:650); exact, /v2/groups/ and /v2/groups/logs/... are writes and history
	{storageHost, http.MethodGet, "/v2/groups", Exact},
	// contacts blob download by cdnNumber (receiving.go:816 -> attachments.go:87 -> web.GetAttachment, web/web.go:226-252)
	{cdn1Host, http.MethodGet, attachmentsPath, Prefix},
	{cdn2Host, http.MethodGet, attachmentsPath, Prefix},
	{cdn3Host, http.MethodGet, attachmentsPath, Prefix},
}

// ChatRules returns a fresh copy of the allow-list for web.SignalHTTPClient, so no caller can change the list another holds.
func ChatRules() []Rule { return append([]Rule(nil), chatRules...) }

// UploadRules returns the allow-list for web.SignalUploadHTTPClient: empty, because its only users are uploads (Upload: true at
// attachments.go:347,372, UploadAttachment, refused).
func UploadRules() []Rule { return []Rule{} }
