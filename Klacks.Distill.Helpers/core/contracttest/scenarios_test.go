// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package contracttest

import (
	"context"
	"encoding/json"
	"testing"
	"time"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/contract"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/session"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/session/sessiontest"
)

const quietTimer = session.DrainQuiet

const signalStayLines = 8

const preludeStart = `{"t":"start","contract":"1.0","storePath":"/var/lib/distill/helpers/0f/1a/store.db","storeKey":"AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8=","idKey":"AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8=","deviceName":"Klacks Distill (read-only)","previewEnabled":true,"logLevel":"warning"}`

var owner = &contract.Self{Key: "2X6XV2P3CR47AGJDN44N6BEHER", Name: "Owner", PhoneLast2: "42"}

func helloOf(steps []Step) contract.Hello {
	for _, s := range steps {
		if Type(s.Msg) == "hello" {
			var h contract.Hello
			_ = json.Unmarshal(s.Msg, &h)
			return h
		}
	}
	return contract.HelloLine("whatsapp", "0.1.0", "go.mau.fi/whatsmeow 3fe87b2", "2026-11-28T08:00:00Z")
}

// messages returns the fixture's helper message lines without t and seq, in order, for the fake to deliver.
func messages(t *testing.T, name string) []contract.Message {
	var out []contract.Message
	for _, s := range Load(t, name) {
		if s.From == "helper" && Type(s.Msg) == "message" {
			var m contract.Message
			_ = json.Unmarshal(s.Msg, &m)
			m.T, m.Seq = "", 0
			out = append(out, m)
		}
	}
	return out
}

func at(s string) time.Time {
	v, _ := time.Parse(time.RFC3339, s)
	return v
}

func TestGoldenStartAndIdle(t *testing.T) {
	replay(t, "start-and-idle.jsonl", &sessiontest.Fake{Self: owner}, false, 0)
}

func TestGoldenDrainThreeMessages(t *testing.T) {
	msgs := messages(t, "drain-three-messages.jsonl")
	replay(t, "drain-three-messages.jsonl", &sessiontest.Fake{Self: owner, OnConnect: func(f *sessiontest.Fake) {
		f.Events.State(contract.StateConnected)
		for _, m := range msgs {
			f.Events.Deliver(context.Background(), m)
		}
		f.Events.QueueComplete()
	}}, false, 0)
}

func TestGoldenDuplicateRedelivery(t *testing.T) {
	msgs := messages(t, "duplicate-redelivery.jsonl")
	replay(t, "duplicate-redelivery.jsonl", &sessiontest.Fake{Self: owner, AfterOpen: func(f *sessiontest.Fake) {
		for _, m := range msgs {
			f.Events.Deliver(context.Background(), m)
		}
	}}, true, 0)
}

func TestGoldenNackAndRedelivery(t *testing.T) {
	msgs := messages(t, "nack-and-redelivery.jsonl")
	replay(t, "nack-and-redelivery.jsonl", &sessiontest.Fake{Self: owner, AfterOpen: func(f *sessiontest.Fake) {
		if !f.Events.Deliver(context.Background(), msgs[0]) {
			f.Events.Deliver(context.Background(), msgs[1])
		}
	}}, true, 0)
}

func TestGoldenRevoked(t *testing.T) {
	msgs := messages(t, "revoked.jsonl")
	replay(t, "revoked.jsonl", &sessiontest.Fake{Self: owner, AfterOpen: func(f *sessiontest.Fake) {
		if f.Events.Deliver(context.Background(), msgs[0]) {
			f.Events.Revoked(msgs[0].ExternalID, false)
		}
	}}, true, 0)
}

func TestGoldenLinkQrRefresh(t *testing.T) {
	replay(t, "link-qr-refresh.jsonl", &sessiontest.Fake{
		OnLink: func(f *sessiontest.Fake, _, _ string) {
			f.Events.State(contract.StateLinking)
			f.Events.LinkStep("qr", "fixture-qr-1-not-a-real-qr", at("2026-11-28T08:01:00Z"))
			f.Events.LinkStep("qr", "fixture-qr-2-not-a-real-qr", at("2026-11-28T08:01:20Z"))
		},
		OnCancel: func(f *sessiontest.Fake) { f.Events.LinkFailed(contract.LinkCancelled) },
	}, false, 0)
}

func TestGoldenLinkSuccess(t *testing.T) {
	replay(t, "link-success.jsonl", &sessiontest.Fake{OnLink: func(f *sessiontest.Fake, method, phone string) {
		if method != "code" || phone != "+41790000042" {
			t.Errorf("link %s %s", method, phone)
		}
		f.Events.LinkStep("code", "ABCD-EFGH", at("2026-11-28T08:03:00Z"))
		f.Events.Linked(*owner)
		f.Events.Traffic(at("2026-11-28T08:02:30Z"))
		f.Events.State(contract.StateConnected)
	}}, false, 0)
}

func TestGoldenLinkExpired(t *testing.T) {
	replay(t, "link-expired.jsonl", &sessiontest.Fake{OnLink: func(f *sessiontest.Fake, _, _ string) {
		f.Events.LinkStep("qr", "fixture-sgnl-link-not-real", at("2026-11-28T08:02:00Z"))
		f.Events.LinkFailed(contract.LinkExpired)
	}}, false, 0)
}

func TestGoldenLoggedOut(t *testing.T) {
	replay(t, "logged-out.jsonl", &sessiontest.Fake{Self: owner, OnConnect: func(f *sessiontest.Fake) {
		f.Events.State(contract.StateConnected)
		f.Events.Terminal(contract.StateLoggedOut, time.Time{})
	}}, true, 0)
}

func TestGoldenOutdated(t *testing.T) {
	replay(t, "outdated.jsonl", &sessiontest.Fake{Self: owner, OnConnect: func(f *sessiontest.Fake) {
		f.Events.Terminal(contract.StateOutdated, time.Time{})
	}}, true, 0)
}

func TestGoldenTempBanned(t *testing.T) {
	replay(t, "temp-banned.jsonl", &sessiontest.Fake{Self: owner, OnConnect: func(f *sessiontest.Fake) {
		f.Events.Terminal(contract.StateTempBanned, sessiontest.FixedNow.Add(24*time.Hour))
	}}, true, 0)
}

func TestGoldenKeysInUse(t *testing.T) {
	replay(t, "keys-in-use.jsonl", &sessiontest.Fake{Self: owner, OnConnect: func(f *sessiontest.Fake) {
		f.Events.Terminal(contract.StateKeysInUse, time.Time{})
	}}, true, 0)
}

func TestGoldenUnlinkConfirmed(t *testing.T) {
	replay(t, "unlink-confirmed.jsonl", &sessiontest.Fake{Self: owner, OnUnlink: func(*sessiontest.Fake) bool { return true }}, true, 0)
}

func TestGoldenUnlinkFailed(t *testing.T) {
	replay(t, "unlink-failed.jsonl", &sessiontest.Fake{Self: owner, OnUnlink: func(*sessiontest.Fake) bool { return false }}, true, 0)
}

func TestGoldenSignalStayHeartbeatThroughTheAck(t *testing.T) {
	msgs := messages(t, "signal-stay-heartbeat.jsonl")
	replay(t, "signal-stay-heartbeat.jsonl", &sessiontest.Fake{Self: owner, OnConnect: func(f *sessiontest.Fake) {
		f.Events.Traffic(at("2026-11-28T08:00:30Z"))
		f.Events.State(contract.StateConnected)
		<-f.Gate("heartbeat")
		f.Events.Deliver(context.Background(), msgs[0])
	}}, false, signalStayLines)
}
