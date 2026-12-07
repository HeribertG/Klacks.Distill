// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package adapter

import (
	"context"
	"errors"
	"net/http"
	"path/filepath"
	"strings"
	"testing"
	"time"

	"github.com/google/uuid"
	"github.com/rs/zerolog"
	"go.mau.fi/mautrix-signal/pkg/libsignalgo"
	"go.mau.fi/mautrix-signal/pkg/signalmeow"
	"go.mau.fi/mautrix-signal/pkg/signalmeow/store"
	"go.mau.fi/mautrix-signal/pkg/signalmeow/web"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/contract"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/ids"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/logsink"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/session"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/sm/mapper"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/sm/netfilter"
)

const testNumber = "+41790000042"

// keepTransports restores the library's HTTP transports after a test that ran Open (they are process globals).
func keepTransports(t *testing.T) {
	t.Helper()
	chat, upload := web.SignalHTTPClient.Transport, web.SignalUploadHTTPClient.Transport
	t.Cleanup(func() {
		web.SignalHTTPClient.Transport, web.SignalUploadHTTPClient.Transport = chat, upload
	})
}

// startParams places the store in t.TempDir. Call it before registering a.Close: cleanups run last in, first out, and Windows cannot
// remove the directory while the store is still open.
func startParams(t *testing.T) session.StartParams {
	t.Helper()
	return session.StartParams{
		StorePath: filepath.Join(t.TempDir(), "store.db"), StoreKey: storeTestKey, IDKey: adapterIDKey, DeviceName: "Distill",
	}
}

// putDevice stores a linked device the way the end of a provisioning does.
func putDevice(t *testing.T, p session.StartParams, aci uuid.UUID) {
	t.Helper()
	ctx := context.Background()
	db, container, err := openStore(ctx, p.StorePath, p.StoreKey)
	if err != nil {
		t.Fatal(err)
	}
	defer db.Close()
	keys, err := libsignalgo.GenerateIdentityKeyPair()
	if err != nil {
		t.Fatal(err)
	}
	data := &store.DeviceData{ACIIdentityKeyPair: keys, ACI: aci, DeviceID: 3, Number: testNumber, Password: "pw"}
	if err := container.PutDevice(ctx, data); err != nil {
		t.Fatal(err)
	}
}

func openAdapter(t *testing.T, p session.StartParams) (*Adapter, *recorder, *contract.Self) {
	t.Helper()
	keepTransports(t)
	a := New(nopSink(), time.Now, func() {})
	t.Cleanup(a.Close)
	rec := newRecorder()
	self, err := a.Open(context.Background(), p, rec)
	if err != nil {
		t.Fatalf("Open: %v", err)
	}
	return a, rec, self
}

func TestOpenWithoutADeviceInstallsTheFiltersAndReportsNotLinked(t *testing.T) {
	keepTransports(t)
	chatBase, uploadBase := web.SignalHTTPClient.Transport, web.SignalUploadHTTPClient.Transport
	a, _, self := openAdapter(t, startParams(t))
	if self != nil {
		t.Fatalf("self = %+v without a device, want nil", self)
	}
	chat, ok := web.SignalHTTPClient.Transport.(*netfilter.Filter)
	if !ok || chat.Base != chatBase || len(chat.Allowed) != len(netfilter.ChatRules()) || chat.OnRefused == nil {
		t.Fatalf("chat transport is %T, want the allow-list on the previous transport", web.SignalHTTPClient.Transport)
	}
	upload, ok := web.SignalUploadHTTPClient.Transport.(*netfilter.Filter)
	if !ok || upload.Base != uploadBase || len(upload.Allowed) != len(netfilter.UploadRules()) {
		t.Fatalf("upload transport is %T, want the (empty) allow-list", web.SignalUploadHTTPClient.Transport)
	}
	if a.client() != nil {
		t.Fatal("a client without a device")
	}
}

func TestARefusedRequestTripsTheHelper(t *testing.T) {
	keepTransports(t)
	p := startParams(t)
	stderr := &syncBuffer{}
	tripped := 0
	a := New(logsinkTo(stderr), time.Now, func() { tripped++ })
	t.Cleanup(a.Close)
	if _, err := a.Open(context.Background(), p, newRecorder()); err != nil {
		t.Fatal(err)
	}
	req, err := http.NewRequest(http.MethodPost, "https://chat.signal.org/v1/accounts/attributes", nil)
	if err != nil {
		t.Fatal(err)
	}
	if _, err := web.SignalHTTPClient.Transport.RoundTrip(req); !errors.Is(err, netfilter.ErrRefused) {
		t.Fatalf("RoundTrip error %v, want refused", err)
	}
	if tripped != 1 || !strings.Contains(stderr.String(), "protocolError") {
		t.Fatalf("tripped %d, stderr %q", tripped, stderr.String())
	}
}

func TestTheTripwireLineSurvivesTheErrorLogLevelAndPrecedesTheTrip(t *testing.T) {
	keepTransports(t)
	p := startParams(t)
	stderr := &syncBuffer{}
	sink := logsinkTo(stderr)
	sink.SetLevel(logsink.LevelError)
	written := ""
	a := New(sink, time.Now, func() { written = stderr.String() })
	t.Cleanup(a.Close)
	if _, err := a.Open(context.Background(), p, newRecorder()); err != nil {
		t.Fatal(err)
	}
	req, err := http.NewRequest(http.MethodPost, "https://chat.signal.org/v1/accounts/attributes", nil)
	if err != nil {
		t.Fatal(err)
	}
	if _, err := web.SignalHTTPClient.Transport.RoundTrip(req); !errors.Is(err, netfilter.ErrRefused) {
		t.Fatalf("RoundTrip error %v, want refused", err)
	}
	if !strings.Contains(written, `"code":"protocolError"`) || !strings.Contains(written, `"level":"error"`) {
		t.Fatalf("stderr at the time of the trip: %q", written)
	}
}

func TestOpenAdoptsTheStoredDeviceWithTheMemoryBuffer(t *testing.T) {
	p := startParams(t)
	aci := uuid.New()
	putDevice(t, p, aci)
	a, _, self := openAdapter(t, p)
	if self == nil {
		t.Fatal("no self for a linked store")
	}
	if want := ids.Key(adapterIDKey, mapper.Network, aci.String()); self.Key != want || self.PhoneLast2 != "42" {
		t.Fatalf("self %+v, want key %s and phoneLast2 42", self, want)
	}
	cli := a.client()
	if cli == nil || cli.SyncContactsOnConnect {
		t.Fatal("no client, or contact sync on connect is on")
	}
	if buffer, ok := cli.Store.EventBuffer.(*eventBuffer); !ok || buffer != a.buffer {
		t.Fatalf("event buffer is %T, want the adapter's memory buffer", cli.Store.EventBuffer)
	}
	if a.ownACI() != aci || a.ownDevice != 3 {
		t.Fatalf("tripwire context own=%s device=%d", a.ownACI(), a.ownDevice)
	}
}

func TestOpenRefusesAZerologLevelAboveTrace(t *testing.T) {
	keepTransports(t)
	level := zerolog.GlobalLevel()
	zerolog.SetGlobalLevel(zerolog.DebugLevel)
	defer zerolog.SetGlobalLevel(level)
	a := New(nopSink(), time.Now, func() {})
	defer a.Close()
	if _, err := a.Open(context.Background(), startParams(t), newRecorder()); !errors.Is(err, errLogLevel) {
		t.Fatalf("Open error %v, want errLogLevel", err)
	}
}

func TestALinkReloadsTheDeviceAndAssignsTheMemoryBufferAgain(t *testing.T) {
	p := startParams(t)
	a, rec, _ := openAdapter(t, p)
	aci := uuid.New()
	putDevice(t, p, aci)
	continued := 0
	responses := make(chan signalmeow.ProvisioningResponse, 3)
	responses <- signalmeow.ProvisioningResponse{State: signalmeow.StateProvisioningURLReceived, ProvisioningURL: "sgnl://linkdevice?uuid=x"}
	responses <- signalmeow.ProvisioningResponse{State: signalmeow.StateProvisioningProcessingResponse, AllowContinue: func() { continued++ }}
	responses <- signalmeow.ProvisioningResponse{State: signalmeow.StateProvisioningDataReceived, ProvisioningData: &store.DeviceData{ACI: aci}}
	a.followProvisioning(context.Background(), responses)

	if continued != 1 {
		t.Fatalf("AllowContinue called %d times, want once after the scan", continued)
	}
	calls := rec.list()
	if len(calls) != 3 || !strings.HasPrefix(calls[0], "linkStep qr sgnl://linkdevice?uuid=x ") || calls[1] != "linked 42" || calls[2] != "state idle" {
		t.Fatalf("calls %q", joined(calls))
	}
	cli := a.client()
	if buffer, ok := cli.Store.EventBuffer.(*eventBuffer); !ok || buffer != a.buffer {
		t.Fatalf("event buffer after the link is %T, want the memory buffer", cli.Store.EventBuffer)
	}
	if cli.SyncContactsOnConnect || a.ownACI() != aci {
		t.Fatal("client or tripwire context not set up after the link")
	}
}

func TestLinkFailures(t *testing.T) {
	cancelled, cancel := context.WithCancel(context.Background())
	cancel()
	tests := []struct {
		name      string
		ctx       context.Context
		responses []signalmeow.ProvisioningResponse
		close     bool
		want      string
	}{
		{"cancelled by Distill", cancelled, nil, true, "linkFailed cancelled"},
		{"cancelled, the library still errs", cancelled, []signalmeow.ProvisioningResponse{
			{State: signalmeow.StateProvisioningError, Err: context.Canceled},
		}, false, "linkFailed cancelled"},
		{"provisioning deadline", context.Background(), []signalmeow.ProvisioningResponse{
			{State: signalmeow.StateProvisioningError, Err: errors.Join(errors.New("read"), context.DeadlineExceeded)},
		}, false, "linkFailed expired"},
		{"provisioning refused", context.Background(), []signalmeow.ProvisioningResponse{
			{State: signalmeow.StateProvisioningError, Err: errors.New("handshake")},
		}, false, "linkFailed networkRefused"},
		{"channel closed", context.Background(), nil, true, "linkFailed networkRefused"},
		{"data without a stored device", context.Background(), []signalmeow.ProvisioningResponse{
			{State: signalmeow.StateProvisioningDataReceived, ProvisioningData: &store.DeviceData{ACI: uuid.New()}},
		}, false, "linkFailed networkRefused"},
	}
	for _, tt := range tests {
		t.Run(tt.name, func(t *testing.T) {
			a, rec, _ := openAdapter(t, startParams(t))
			ch := make(chan signalmeow.ProvisioningResponse, len(tt.responses))
			for _, r := range tt.responses {
				ch <- r
			}
			if tt.close {
				close(ch)
			}
			a.followProvisioning(tt.ctx, ch)
			if got := joined(rec.list()); got != tt.want {
				t.Fatalf("calls %q, want %q", got, tt.want)
			}
		})
	}
}

func TestACancelAtTheEndOfProvisioningStillReportsTheStoredDevice(t *testing.T) {
	p := startParams(t)
	a, rec, _ := openAdapter(t, p)
	aci := uuid.New()
	putDevice(t, p, aci)
	cancelled, cancel := context.WithCancel(context.Background())
	cancel()
	responses := make(chan signalmeow.ProvisioningResponse, 1)
	go func() {
		time.Sleep(20 * time.Millisecond)
		responses <- signalmeow.ProvisioningResponse{State: signalmeow.StateProvisioningDataReceived, ProvisioningData: &store.DeviceData{ACI: aci}}
		close(responses)
	}()
	a.followProvisioning(cancelled, responses)
	if got := joined(rec.list()); got != "linked 42 | state idle" {
		t.Fatalf("calls %q, want the late device reported as linked", got)
	}
	if a.ownACI() != aci {
		t.Fatal("the late device was not adopted")
	}
}

func TestACancelledLinkIsNotContinuedAfterTheScan(t *testing.T) {
	a, rec, _ := openAdapter(t, startParams(t))
	cancelled, cancel := context.WithCancel(context.Background())
	cancel()
	continued := 0
	responses := make(chan signalmeow.ProvisioningResponse, 2)
	responses <- signalmeow.ProvisioningResponse{State: signalmeow.StateProvisioningProcessingResponse, AllowContinue: func() { continued++ }}
	responses <- signalmeow.ProvisioningResponse{State: signalmeow.StateProvisioningError, Err: errors.New("timeout waiting for provisioning continue")}
	a.followProvisioning(cancelled, responses)
	if continued != 0 {
		t.Fatal("a link Distill cancelled was continued")
	}
	if got := joined(rec.list()); got != "linkFailed cancelled" {
		t.Fatalf("calls %q", got)
	}
}

func TestADrainThatNeverEndsIsBoundedAndCancelled(t *testing.T) {
	ta := newTestAdapter(t)
	timers := &fakeAfter{}
	ta.after = timers.after
	cancelled, cancel := context.WithCancel(context.Background())
	cancel()
	responses := make(chan signalmeow.ProvisioningResponse)
	done := make(chan struct{})
	go func() {
		ta.followProvisioning(cancelled, responses)
		close(done)
	}()
	waitFor(t, "the drain bound", func() bool { return timers.count() == 1 })
	if timers.wait(0) != provisioningDrain {
		t.Fatalf("drain bound %v, want %v", timers.wait(0), provisioningDrain)
	}
	timers.fire(0)
	<-done
	if got := joined(ta.rec.list()); got != "linkFailed cancelled" {
		t.Fatalf("calls %q", got)
	}
}

func TestA499OnTheProvisioningHandshakeFailsTheLinkAsOutdated(t *testing.T) {
	ta := newTestAdapter(t)
	ta.onHTTPStatus(netfilter.ProvisioningSocketPath, statusOutdated)
	if ta.linkOutdated.Load() {
		t.Fatal("a 499 outside a link marked the link outdated")
	}
	ta.linking.Store(true)
	ta.onHTTPStatus(netfilter.ProvisioningSocketPath, statusOutdated)
	responses := make(chan signalmeow.ProvisioningResponse, 1)
	responses <- signalmeow.ProvisioningResponse{State: signalmeow.StateProvisioningError, Err: errors.New("handshake")}
	ta.followProvisioning(context.Background(), responses)
	if got := joined(ta.rec.list()); got != "linkFailed outdated" {
		t.Fatalf("calls %q", got)
	}
	if ta.outdatedSeen.Load() {
		t.Fatal("a provisioning 499 stopped the account as outdated")
	}
}

func TestA499OnTheLinkConfirmSocketFailsTheLinkAsOutdated(t *testing.T) {
	ta := newTestAdapter(t)
	ta.linking.Store(true)
	ta.onHTTPStatus(netfilter.ChatSocketPath, statusOutdated)
	responses := make(chan signalmeow.ProvisioningResponse, 1)
	responses <- signalmeow.ProvisioningResponse{State: signalmeow.StateProvisioningError, Err: errors.New("confirm")}
	ta.followProvisioning(context.Background(), responses)
	ta.Close()
	if got := joined(ta.rec.list()); got != "linkFailed outdated" {
		t.Fatalf("calls %q, want only the outdated link failure", got)
	}
}

func TestACodeLinkIsRefused(t *testing.T) {
	ta := newTestAdapter(t)
	ta.linkDevice(context.Background(), contract.LinkCode, "+41790000042")
	if got := joined(ta.rec.list()); got != "linkFailed networkRefused" {
		t.Fatalf("calls %q", got)
	}
}

func TestUnlinkForgetsOnlyAfterTheServerConfirmed(t *testing.T) {
	for _, confirmed := range []bool{true, false} {
		ta := newTestAdapter(t)
		forgot := 0
		ta.unlink = func(context.Context) bool { return confirmed }
		ta.forget = func(context.Context) error { forgot++; return nil }
		if got := ta.Unlink(context.Background()); got != confirmed {
			t.Fatalf("Unlink = %t, want %t", got, confirmed)
		}
		if (forgot == 1) != confirmed {
			t.Fatalf("confirmed %t: forget ran %d times", confirmed, forgot)
		}
	}
}

func TestForgetDeletesTheDeviceFromTheStore(t *testing.T) {
	p := startParams(t)
	putDevice(t, p, uuid.New())
	a, _, _ := openAdapter(t, p)
	if err := a.forgetDevice(context.Background()); err != nil {
		t.Fatalf("forgetDevice: %v", err)
	}
	devices, err := a.container.GetAllDevices(context.Background())
	if err != nil || len(devices) != 0 {
		t.Fatalf("devices %d after forget (err %v), want 0", len(devices), err)
	}
}

func TestTheTripwireJudgesEveryOutgoingRequest(t *testing.T) {
	ta := newTestAdapter(t)
	ta.recent.Add(peerACI.String())
	allowed := []struct{ verb, path string }{
		{"PUT", "/v1/messages/" + ownACI.String()},
		{"PUT", "/v1/messages/" + peerACI.String()},
		{"PUT", "/v1/devices/capabilities"},
	}
	for _, r := range allowed {
		ta.onRequest(r.verb, r.path)
	}
	if n := ta.tripped.Load(); n != 0 {
		t.Fatalf("an allowed request tripped (%d)", n)
	}
	ta.onRequest("PUT", "/v1/messages/"+otherACI.String())
	if n := ta.tripped.Load(); n != 1 {
		t.Fatalf("a message to a stranger tripped %d times, want 1", n)
	}
	ta.onRequest("DELETE", "/v1/devices/2")
	if n := ta.tripped.Load(); n != 2 {
		t.Fatal("an unlink outside unlinking passed")
	}
	ta.setUnlinking(true)
	ta.onRequest("DELETE", "/v1/devices/2")
	ta.setUnlinking(false)
	if n := ta.tripped.Load(); n != 2 {
		t.Fatal("the own unlink while unlinking tripped")
	}
	ta.onRequest("GET", "/v2/config")
	if n := ta.tripped.Load(); n != 2 || !strings.Contains(ta.stderr.String(), "libraryWarning") {
		t.Fatalf("a warn request tripped or wrote no warning: %q", ta.stderr.String())
	}
}

// A request line the bridge cannot read and the transfer archive request both reach the tripwire through the bridge and trip.
func TestAnUnreadableRequestLineAndTheTransferArchiveTrip(t *testing.T) {
	ta := newTestAdapter(t)
	lines := []string{
		`{"level":"debug","request_verb":"PUT","request_path":5,"message":"Sending WS request"}`,
		`{"level":"debug","request_path":"/v2/keys","message":"Sending WS request"}`,
		`{"level":"debug","request_verb":"GET","request_path":"/v1/devices/transfer_archive?timeout=60","message":"Sending WS request"}`,
	}
	for i, line := range lines {
		if _, err := ta.bridge.Write([]byte(line + "\n")); err != nil {
			t.Fatal(err)
		}
		if n := ta.tripped.Load(); int(n) != i+1 {
			t.Fatalf("line %d: tripped %d times, want %d", i, n, i+1)
		}
	}
	if ta.seenAllow.Load() {
		t.Fatal("a stopped request counted as liveness")
	}
}

type roundTripFunc func(*http.Request) (*http.Response, error)

func (f roundTripFunc) RoundTrip(r *http.Request) (*http.Response, error) { return f(r) }

// The name lookups (E9) reach the network only through requests the tripwire and the allow-list pass: the profile read on the
// unauthed socket, the group credentials on the authed socket and the group read over HTTP.
func TestTheNameLookupsPassTheTripwireAndTheAllowList(t *testing.T) {
	keepTransports(t)
	passed := 0
	web.SignalHTTPClient.Transport = roundTripFunc(func(*http.Request) (*http.Response, error) {
		passed++
		return &http.Response{StatusCode: http.StatusOK, Body: http.NoBody}, nil
	})
	p := startParams(t)
	stderr := &syncBuffer{}
	tripped := 0
	a := New(logsinkTo(stderr), time.Now, func() { tripped++ })
	t.Cleanup(a.Close)
	if _, err := a.Open(context.Background(), p, newRecorder()); err != nil {
		t.Fatal(err)
	}
	a.onRequest(http.MethodGet, "/v1/profile/"+peerACI.String())
	a.onRequest(http.MethodGet, "/v1/profile/"+peerACI.String()+"/abc/def?credentialType=expiringProfileKey")
	a.onRequest(http.MethodGet, "/v1/certificate/auth/group?redemptionStartSeconds=1&redemptionEndSeconds=2")
	a.onRequest(http.MethodGet, "/v1/storage/auth")
	req, err := http.NewRequest(http.MethodGet, "https://storage.signal.org/v2/groups", nil)
	if err != nil {
		t.Fatal(err)
	}
	if _, err := web.SignalHTTPClient.Transport.RoundTrip(req); err != nil {
		t.Fatalf("group read refused: %v", err)
	}
	if tripped != 0 || passed != 1 || stderr.String() != "" {
		t.Fatalf("tripped %d, passed %d, stderr %q", tripped, passed, stderr.String())
	}
}
