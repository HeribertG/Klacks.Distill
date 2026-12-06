// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package netfilter

import (
	"errors"
	"io"
	"net/http"
	"strings"
	"testing"
)

type countingBase struct{ calls int }

func (b *countingBase) RoundTrip(*http.Request) (*http.Response, error) {
	b.calls++
	return &http.Response{StatusCode: http.StatusOK, Body: http.NoBody}, nil
}

type trackedBody struct {
	io.Reader
	closed bool
}

func (b *trackedBody) Close() error {
	b.closed = true
	return nil
}

func newFilter(rules []Rule) (*Filter, *countingBase, *int) {
	base := &countingBase{}
	refused := 0
	return &Filter{Base: base, Allowed: rules, OnRefused: func() { refused++ }}, base, &refused
}

func request(t *testing.T, method, url string) *http.Request {
	t.Helper()
	r, err := http.NewRequest(method, url, nil)
	if err != nil {
		t.Fatalf("NewRequest(%q): %v", url, err)
	}
	return r
}

func handshake(t *testing.T, url string) *http.Request {
	t.Helper()
	r := request(t, http.MethodGet, url)
	r.Header.Set("Connection", "Upgrade")
	r.Header.Set("Upgrade", "websocket")
	return r
}

func TestChatRulesPassTheLibraryRequests(t *testing.T) {
	cases := []*http.Request{
		handshake(t, "https://chat.signal.org/v1/websocket/provisioning/"),
		handshake(t, "https://chat.signal.org/v1/websocket/"),
		handshake(t, "https://aci.1:secret@chat.signal.org/v1/websocket/"),
		handshake(t, "https://chat.signal.org:443/v1/websocket/"),
		request(t, http.MethodGet, "https://storage.signal.org/v1/storage/manifest"),
		request(t, http.MethodGet, "https://storage.signal.org/v1/storage/manifest/version/42"),
		request(t, http.MethodPut, "https://storage.signal.org/v1/storage/read"),
		request(t, http.MethodGet, "https://storage.signal.org/v2/groups"),
		request(t, http.MethodGet, "https://cdn.signal.org/attachments/12345"),
		request(t, http.MethodGet, "https://cdn2.signal.org/attachments/abcDEF_-xyz"),
		request(t, http.MethodGet, "https://cdn3.signal.org/attachments/abc"),
	}
	for _, r := range cases {
		t.Run(r.Method+" "+r.URL.Redacted(), func(t *testing.T) {
			f, base, refused := newFilter(ChatRules())
			resp, err := f.RoundTrip(r)
			if err != nil {
				t.Fatalf("RoundTrip: %v", err)
			}
			_ = resp.Body.Close()
			if base.calls != 1 || *refused != 0 {
				t.Fatalf("base calls = %d, refused = %d; want 1, 0", base.calls, *refused)
			}
		})
	}
}

func TestChatRulesRefuseEverythingElse(t *testing.T) {
	cases := []struct {
		name string
		r    *http.Request
	}{
		{"group history", request(t, http.MethodGet, "https://storage.signal.org/v2/groups/logs/3")},
		{"group avatar form", request(t, http.MethodGet, "https://storage.signal.org/v2/groups/avatar/form")},
		{"group write path", request(t, http.MethodPut, "https://storage.signal.org/v2/groups/")},
		{"group read with trailing slash", request(t, http.MethodGet, "https://storage.signal.org/v2/groups/")},
		{"group patch", request(t, http.MethodPatch, "https://storage.signal.org/v2/groups")},
		{"manifest look-alike", request(t, http.MethodGet, "https://storage.signal.org/v1/storage/manifestX")},
		{"manifest version root without slash", request(t, http.MethodGet, "https://storage.signal.org/v1/storage/manifest/version")},
		{"storage write", request(t, http.MethodPut, "https://storage.signal.org/v1/storage")},
		{"storage read with get", request(t, http.MethodGet, "https://storage.signal.org/v1/storage/read")},
		{"socket without trailing slash", handshake(t, "https://chat.signal.org/v1/websocket")},
		{"socket with post", request(t, http.MethodPost, "https://chat.signal.org/v1/websocket/")},
		{"socket on the storage host", handshake(t, "https://storage.signal.org/v1/websocket/")},
		{"manifest on the chat host", request(t, http.MethodGet, "https://chat.signal.org/v1/storage/manifest")},
		{"attachment on the storage host", request(t, http.MethodGet, "https://storage.signal.org/attachments/1")},
		{"attachment upload", request(t, http.MethodPut, "https://cdn2.signal.org/attachments/1")},
		{"attachment dot segments", request(t, http.MethodGet, "https://cdn.signal.org/attachments/../v1/x")},
		{"attachment encoded dot segments", request(t, http.MethodGet, "https://cdn.signal.org/attachments/%2E%2E/v1/x")},
		{"cdsi handshake", handshake(t, "https://u:p@cdsi.signal.org/v1/15637fa1e54fe655176d3df1a9f94b87c01ed377acaa570682dc5d72c95ef07b/discovery")},
		{"cdn0 is no host", request(t, http.MethodGet, "https://cdn0.signal.org/attachments/1")},
		{"look-alike host", request(t, http.MethodGet, "https://chat.signal.org.example.com/v1/websocket/")},
		{"other port", handshake(t, "https://chat.signal.org:8443/v1/websocket/")},
		{"plain http", handshake(t, "http://chat.signal.org/v1/websocket/")},
		{"websocket scheme", handshake(t, "wss://chat.signal.org/v1/websocket/")},
		{"chat api over http", request(t, http.MethodGet, "https://chat.signal.org/v1/profile/x")},
		{"upload location", request(t, http.MethodPost, "https://storage.googleapis.com/upload")},
	}
	for _, c := range cases {
		t.Run(c.name, func(t *testing.T) {
			f, base, refused := newFilter(ChatRules())
			resp, err := f.RoundTrip(c.r)
			if resp != nil || !errors.Is(err, ErrRefused) {
				t.Fatalf("RoundTrip = %v, %v; want nil, ErrRefused", resp, err)
			}
			if base.calls != 0 || *refused != 1 {
				t.Fatalf("base calls = %d, refused = %d; want 0, 1", base.calls, *refused)
			}
		})
	}
}

func TestUploadRulesRefuseEverything(t *testing.T) {
	for _, r := range []*http.Request{
		request(t, http.MethodPut, "https://cdn2.signal.org/attachments/1"),
		request(t, http.MethodPost, "https://cdn3.signal.org/upload"),
		request(t, http.MethodGet, "https://storage.signal.org/v1/storage/manifest"),
		handshake(t, "https://chat.signal.org/v1/websocket/"),
	} {
		f, base, refused := newFilter(UploadRules())
		if _, err := f.RoundTrip(r); !errors.Is(err, ErrRefused) {
			t.Fatalf("RoundTrip(%s) error = %v, want ErrRefused", r.URL, err)
		}
		if base.calls != 0 || *refused != 1 {
			t.Fatalf("base calls = %d, refused = %d; want 0, 1", base.calls, *refused)
		}
	}
}

func TestRefusalClosesTheBodyAndHidesTheURL(t *testing.T) {
	f, _, refused := newFilter(ChatRules())
	r := request(t, http.MethodPost, "https://aci.1:secret@chat.signal.org/v1/accounts/name")
	body := &trackedBody{Reader: strings.NewReader("x")}
	r.Body = body
	_, err := f.RoundTrip(r)
	if err != ErrRefused {
		t.Fatalf("error = %v, want the ErrRefused sentinel itself", err)
	}
	if strings.Contains(err.Error(), "secret") || strings.Contains(err.Error(), "signal.org") {
		t.Fatalf("error %q carries the URL", err)
	}
	if !body.closed {
		t.Fatal("a refused request's body must be closed")
	}
	if *refused != 1 {
		t.Fatalf("refused = %d, want 1", *refused)
	}
}

func TestOnRefusedIsCalledOncePerRefusal(t *testing.T) {
	f, _, refused := newFilter(ChatRules())
	for i := 0; i < 3; i++ {
		_, _ = f.RoundTrip(request(t, http.MethodGet, "https://cdsi.signal.org/x"))
	}
	if *refused != 3 {
		t.Fatalf("refused = %d, want 3", *refused)
	}
}

func TestNilOnRefusedStillRefuses(t *testing.T) {
	base := &countingBase{}
	f := &Filter{Base: base, Allowed: ChatRules()}
	if _, err := f.RoundTrip(request(t, http.MethodGet, "https://cdsi.signal.org/x")); !errors.Is(err, ErrRefused) {
		t.Fatalf("error = %v, want ErrRefused", err)
	}
	if base.calls != 0 {
		t.Fatalf("base calls = %d, want 0", base.calls)
	}
}

func TestNilBaseFailsWithoutAFallback(t *testing.T) {
	refused := 0
	f := &Filter{Allowed: ChatRules(), OnRefused: func() { refused++ }}
	r := handshake(t, "https://chat.signal.org/v1/websocket/")
	body := &trackedBody{Reader: strings.NewReader("")}
	r.Body = body
	if _, err := f.RoundTrip(r); !errors.Is(err, ErrNoBase) {
		t.Fatalf("error = %v, want ErrNoBase", err)
	}
	if !body.closed || refused != 0 {
		t.Fatalf("body closed = %v, refused = %d; want true, 0", body.closed, refused)
	}
}

func TestNilURLIsRefused(t *testing.T) {
	f, base, refused := newFilter(ChatRules())
	if _, err := f.RoundTrip(&http.Request{Method: http.MethodGet}); !errors.Is(err, ErrRefused) {
		t.Fatalf("error = %v, want ErrRefused", err)
	}
	if base.calls != 0 || *refused != 1 {
		t.Fatalf("base calls = %d, refused = %d; want 0, 1", base.calls, *refused)
	}
}

func TestNilFilterDoesNotPanic(t *testing.T) {
	var f *Filter
	r := handshake(t, "https://chat.signal.org/v1/websocket/")
	body := &trackedBody{Reader: strings.NewReader("")}
	r.Body = body
	if _, err := f.RoundTrip(r); !errors.Is(err, ErrNoBase) {
		t.Fatalf("error = %v, want ErrNoBase", err)
	}
	if !body.closed {
		t.Fatal("the body must be closed")
	}
}

func TestRuleListsAreFreshCopies(t *testing.T) {
	first := ChatRules()
	first[0].Host = "evil.example.com"
	if ChatRules()[0].Host == "evil.example.com" {
		t.Fatal("changing a returned ChatRules list must not change the next one")
	}
	upload := UploadRules()
	_ = append(upload, Rule{Host: chatHost})
	if len(UploadRules()) != 0 {
		t.Fatal("UploadRules must stay empty")
	}
}

type statusBase struct{ code int }

func (b statusBase) RoundTrip(*http.Request) (*http.Response, error) {
	return &http.Response{StatusCode: b.code, Body: http.NoBody}, nil
}

func TestOnStatusSeesTheAnsweredStatusAndPath(t *testing.T) {
	var paths []string
	var codes []int
	f := &Filter{Base: statusBase{code: 499}, Allowed: ChatRules(), OnStatus: func(path string, code int) {
		paths, codes = append(paths, path), append(codes, code)
	}}
	if _, err := f.RoundTrip(handshake(t, "https://chat.signal.org/v1/websocket/")); err != nil {
		t.Fatal(err)
	}
	if _, err := f.RoundTrip(handshake(t, "https://chat.signal.org/v1/websocket/provisioning/")); err != nil {
		t.Fatal(err)
	}
	if len(codes) != 2 || codes[0] != 499 || paths[0] != ChatSocketPath || paths[1] != ProvisioningSocketPath {
		t.Fatalf("paths %v codes %v", paths, codes)
	}
}

func TestOnStatusIsNotCalledForARefusalOrWithoutAResponse(t *testing.T) {
	calls := 0
	f := &Filter{Base: failingBase{}, Allowed: ChatRules(), OnStatus: func(string, int) { calls++ }}
	_, _ = f.RoundTrip(request(t, http.MethodPost, "https://chat.signal.org/v1/accounts"))
	_, _ = f.RoundTrip(handshake(t, "https://chat.signal.org/v1/websocket/"))
	if calls != 0 {
		t.Fatalf("OnStatus called %d times, want 0", calls)
	}
	f = &Filter{Base: &countingBase{}, Allowed: ChatRules()}
	if _, err := f.RoundTrip(handshake(t, "https://chat.signal.org/v1/websocket/")); err != nil {
		t.Fatal("a nil OnStatus must not change the result")
	}
}

type failingBase struct{}

func (failingBase) RoundTrip(*http.Request) (*http.Response, error) { return nil, errors.New("dial") }
