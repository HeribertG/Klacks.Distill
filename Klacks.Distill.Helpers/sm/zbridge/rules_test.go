// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package zbridge

import "testing"

const (
	ownACI      = "0a1b2c3d-1111-2222-3333-444455556666"
	ownACIUpper = "0A1B2C3D-1111-2222-3333-444455556666"
	peerACI     = "6f1c2d3e-aaaa-bbbb-cccc-0123456789ab"
	peerUpper   = "6F1C2D3E-AAAA-BBBB-CCCC-0123456789AB"
	strangerACI = "11111111-2222-3333-4444-555555555555"
	verbGet     = "GET"
	verbPut     = "PUT"
	verbDelete  = "DELETE"
	verbPost    = "POST"
	ownDeviceID = 3
)

func TestForbiddenRequest(t *testing.T) {
	recent := func(id string) bool { return normaliseServiceID(id) == peerACI }
	cases := []struct {
		name      string
		verb      string
		path      string
		own       string
		unlinking bool
		want      Verdict
	}{
		{"message to own aci", verbPut, "/v1/messages/" + ownACI, ownACI, false, Allow},
		{"message to own aci, uppercase path", verbPut, "/v1/messages/" + ownACIUpper, ownACI, false, Allow},
		{"message to own aci, uppercase own", verbPut, "/v1/messages/" + ownACI, ownACIUpper, false, Allow},
		{"message to own aci with query", verbPut, "/v1/messages/" + ownACI + "?story=false", ownACI, false, Allow},
		{"message to recent sender", verbPut, "/v1/messages/" + peerACI, ownACI, false, Allow},
		{"message to recent sender, uppercase", verbPut, "/v1/messages/" + peerUpper, ownACI, false, Allow},
		{"message to aci-prefixed recent sender", verbPut, "/v1/messages/ACI:" + peerACI, ownACI, false, Allow},
		{"message to stranger", verbPut, "/v1/messages/" + strangerACI, ownACI, false, Stop},
		{"message to pni of recent sender", verbPut, "/v1/messages/PNI:" + peerACI, ownACI, false, Stop},
		{"message to pni of own uuid", verbPut, "/v1/messages/PNI:" + ownACI, ownACI, false, Stop},
		{"message with empty own", verbPut, "/v1/messages/" + strangerACI, "", false, Stop},
		{"message to recent sender with empty own", verbPut, "/v1/messages/" + peerACI, "", false, Stop},
		{"message to recent sender with malformed own", verbPut, "/v1/messages/" + peerACI, "not-a-uuid", false, Stop},
		{"message to recent sender with a pni as own", verbPut, "/v1/messages/" + peerACI, "PNI:" + ownACI, false, Stop},
		{"message with empty dest", verbPut, "/v1/messages/", ownACI, false, Stop},
		{"message with empty dest and query", verbPut, "/v1/messages/?x=1", ownACI, false, Stop},
		{"message with sub path", verbPut, "/v1/messages/" + peerACI + "/x", ownACI, false, Stop},
		{"message with malformed dest", verbPut, "/v1/messages/not-a-uuid", ownACI, false, Stop},
		{"multi recipient", verbPut, "/v1/messages/multi_recipient?ts=1&urgent=true&online=false", ownACI, false, Stop},
		{"multi recipient even while unlinking", verbPut, "/v1/messages/multi_recipient", ownACI, true, Stop},
		{"message read is not a send", verbGet, "/v1/messages/" + strangerACI, ownACI, false, Warn},
		{"message with leading double slash to stranger", verbPut, "//v1/messages/" + strangerACI, ownACI, false, Stop},
		{"message with leading double slash to recent sender", verbPut, "//v1/messages/" + peerACI, ownACI, false, Allow},
		{"message with inner double slash", verbPut, "/v1//messages/" + strangerACI, ownACI, false, Stop},
		{"message with double slash before dest", verbPut, "/v1/messages//" + strangerACI, ownACI, false, Stop},
		{"message root without dest", verbPut, "/v1/messages", ownACI, false, Stop},
		{"message root without dest with query", verbPut, "/v1/messages?x=1", ownACI, false, Stop},
		{"message root look-alike", verbPut, "/v1/messagesX", ownACI, false, Stop},
		{"message with trailing slash", verbPut, "/v1/messages/" + peerACI + "/", ownACI, false, Stop},

		{"unlink while unlinking", verbDelete, "/v1/devices/3", ownACI, true, Allow},
		{"unlink with double slash", verbDelete, "/v1//devices/3", ownACI, true, Allow},
		{"unlink of a foreign device", verbDelete, "/v1/devices/1", ownACI, true, Stop},
		{"unlink of a foreign device, double slash", verbDelete, "//v1/devices/1", ownACI, false, Stop},
		{"unlink with leading zero", verbDelete, "/v1/devices/03", ownACI, true, Stop},
		{"unlink while not unlinking", verbDelete, "/v1/devices/3", ownACI, false, Stop},
		{"delete of another devices path", verbDelete, "/v1/devices/capabilities", ownACI, true, Stop},
		{"delete of devices root", verbDelete, "/v1/devices/", ownACI, true, Stop},
		{"capabilities", verbPut, "/v1/devices/capabilities", ownACI, false, Allow},
		{"transfer archive", verbGet, "/v1/devices/transfer_archive?timeout=60", ownACI, false, Stop},
		{"transfer archive while unlinking", verbGet, "/v1/devices/transfer_archive", ownACI, true, Stop},
		{"capabilities read", verbGet, "/v1/devices/capabilities", ownACI, false, Stop},
		{"capabilities with sub path", verbPut, "/v1/devices/capabilities/x", ownACI, false, Stop},
		{"capabilities with double slash", verbPut, "/v1//devices/capabilities", ownACI, false, Allow},
		{"device link", verbPut, "/v1/devices/link", ownACI, false, Stop},
		{"device list", verbGet, "/v1/devices", ownACI, false, Stop},
		{"device list with slash", verbGet, "/v1/devices/", ownACI, false, Stop},
		{"devices root write", verbPut, "/v1/devices?x=1", ownACI, false, Stop},
		{"own device read", verbGet, "/v1/devices/3", ownACI, true, Stop},
		{"own device write while unlinking", verbPut, "/v1/devices/3", ownACI, true, Stop},
		{"devices look-alike", verbGet, "/v1/devicesX", ownACI, false, Warn},
		{"archives", verbGet, "/v1/archives/auth", ownACI, false, Stop},
		{"archives root", verbPut, "/v1/archives", ownACI, false, Stop},
		{"backup", verbGet, "/v1/backup/auth", ownACI, false, Stop},
		{"backup root", verbPost, "/v1/backup", ownACI, false, Stop},

		{"key counts aci", verbGet, "/v2/keys?identity=aci", ownACI, false, Allow},
		{"key upload pni", verbPut, "/v2/keys?identity=pni", ownACI, false, Allow},
		{"pre key of all devices", verbGet, "/v2/keys/" + peerACI + "/*?pq=true", ownACI, false, Allow},
		{"pre key of one device", verbGet, "/v2/keys/" + peerACI + "/2?pq=true", ownACI, false, Allow},
		{"pre key of a pni", verbGet, "/v2/keys/PNI:" + peerACI + "/*?pq=true", ownACI, false, Allow},
		{"keys look-alike", verbGet, "/v2/keysX", ownACI, false, Warn},
		{"key upload to a sub path", verbPut, "/v2/keys/signed", ownACI, false, Warn},
		{"delivery certificate", verbGet, "/v1/certificate/delivery?includeE164=false", ownACI, false, Allow},
		{"group certificate", verbGet, "/v1/certificate/auth/group?redemptionStartSeconds=1&redemptionEndSeconds=2", ownACI, false, Allow},
		{"profile read", verbGet, "/v1/profile/" + peerACI, ownACI, false, Allow},
		{"profile read with version and credential", verbGet, "/v1/profile/" + peerACI + "/abcd/ef01?credentialType=expiringProfileKey", ownACI, false, Allow},
		{"storage auth", verbGet, "/v1/storage/auth", ownACI, false, Allow},

		{"directory auth", verbGet, "/v2/directory/auth", ownACI, false, Stop},
		{"directory v1", verbGet, "/v1/directory", ownACI, false, Stop},
		{"attachments v1", verbGet, "/v1/attachments/form", ownACI, false, Stop},
		{"attachments v4", verbGet, "/v4/attachments/form/upload?uploadLength=10", ownACI, false, Stop},
		{"sticker", verbGet, "/v1/sticker/pack/form/3", ownACI, false, Stop},
		{"payments", verbGet, "/v1/payments/auth", ownACI, false, Stop},
		{"challenge", verbPut, "/v1/challenge", ownACI, false, Stop},
		{"accounts name", verbPut, "/v1/accounts/name", ownACI, false, Stop},
		{"accounts push", verbDelete, "/v1/accounts/gcm", ownACI, false, Stop},
		{"accounts read", verbGet, "/v1/accounts/whoami", ownACI, false, Stop},
		{"profile write", verbPut, "/v1/profile", ownACI, false, Stop},
		{"profile write with query", verbPut, "/v1/profile?x=1", ownACI, false, Stop},
		{"directory uppercase", verbGet, "/V2/DIRECTORY/auth", ownACI, false, Stop},
		{"directory with double slash", verbGet, "//v2//directory/auth", ownACI, false, Stop},
		{"accounts with double slash", verbPut, "/v1/accounts//name", ownACI, false, Stop},
		{"storage auth with double slash", verbGet, "/v1//storage/auth", ownACI, false, Allow},

		{"empty verb", "", "/v2/keys", ownACI, false, Stop},
		{"empty path", verbGet, "", ownACI, false, Stop},
		{"empty verb and path", "", "", ownACI, false, Stop},
		{"path that is only a query", verbGet, "?x=1", ownACI, false, Stop},

		{"remote config", verbGet, "/v2/config", ownACI, false, Warn},
		{"config v1 is not listed", verbGet, "/v1/config", ownACI, false, Warn},
		{"unknown post", verbPost, "/v1/something", ownACI, false, Warn},
		{"profile post", verbPost, "/v1/profile/" + peerACI, ownACI, false, Warn},
		{"storage auth look-alike", verbGet, "/v1/storage/authX", ownACI, false, Warn},
		{"directory look-alike", verbGet, "/v1/directoryX", ownACI, false, Warn},
	}
	for _, c := range cases {
		t.Run(c.name, func(t *testing.T) {
			ctx := Context{Own: c.own, OwnDevice: ownDeviceID, Unlinking: c.unlinking, Recent: recent}
			if got := ForbiddenRequest(c.verb, c.path, ctx); got != c.want {
				t.Fatalf("ForbiddenRequest(%q, %q) = %v, want %v", c.verb, c.path, got, c.want)
			}
		})
	}
}

func TestTheZeroVerdictIsStop(t *testing.T) {
	var v Verdict
	if v != Stop {
		t.Fatalf("zero Verdict = %v, want Stop", v)
	}
}

func TestNormaliseServiceID(t *testing.T) {
	cases := map[string]string{
		peerACI:                                peerACI,
		peerUpper:                              peerACI,
		"ACI:" + peerUpper:                     peerACI,
		"aci:" + peerACI:                       peerACI,
		"PNI:" + peerUpper:                     "pni:" + peerACI,
		peerACI + "?x=1":                       peerACI,
		"":                                     "",
		"multi_recipient":                      "",
		peerACI + "/x":                         "",
		"PNI:":                                 "",
		"XYZ:" + peerACI:                       "",
		"6f1c2d3e-aaaa-bbbb-cccc-0123":         "",
		"6f1c2d3eXaaaaXbbbbXccccX0123456789ab": "",
		"gggggggg-aaaa-bbbb-cccc-0123456789ab": "",
	}
	for in, want := range cases {
		got := normaliseServiceID(in)
		if got != want {
			t.Fatalf("normaliseServiceID(%q) = %q, want %q", in, got, want)
		}
		if normaliseServiceID(got) != got {
			t.Fatalf("normaliseServiceID is not idempotent for %q", in)
		}
	}
}

func TestUnlinkNeedsAKnownOwnDevice(t *testing.T) {
	for _, own := range []int{0, -1} {
		ctx := Context{Own: ownACI, OwnDevice: own, Unlinking: true}
		if got := ForbiddenRequest(verbDelete, "/v1/devices/0", ctx); got != Stop {
			t.Fatalf("own device %d: verdict %v, want Stop", own, got)
		}
	}
	ctx := Context{Own: ownACI, OwnDevice: 1, Unlinking: true}
	if got := ForbiddenRequest(verbDelete, "/v1/devices/1", ctx); got != Allow {
		t.Fatalf("own device 1: verdict %v, want Allow", got)
	}
	if got := ForbiddenRequest(verbDelete, "/v1/devices/3", ctx); got != Stop {
		t.Fatalf("device 3 with own device 1: verdict %v, want Stop", got)
	}
}
