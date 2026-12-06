// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Package netfilter is the HTTP allow-list behind the Signal library's two HTTP clients: a request passes to the previous
// Transport only if its URL matches a Rule (scheme https, host without port or with port 443, method, path); everything else is
// refused before any byte leaves the process. It imports no library package; the hosts and paths are own constants with the
// library call site named beside each. Parameters: Base is the previous Transport, Allowed the rules (ChatRules() or
// UploadRules()), OnRefused the hook called once per refused request, OnStatus the optional hook that sees the status code of
// every answered request.
package netfilter

import (
	"errors"
	"net/http"
	"strings"
)

const (
	schemeHTTPS = "https"
	portHTTPS   = "443"
	segmentSep  = "/"
	dotSegment  = "."
	dotDot      = ".."
)

// ErrRefused is returned for a request outside the allow-list. It is a fixed sentinel: the URL (which carries basic-auth
// credentials on the authed socket handshake) is never formatted into it.
var ErrRefused = errors.New("netfilter: request refused by the allow-list")

// ErrNoBase is returned for an allowed request when Base is nil; there is deliberately no fallback to http.DefaultTransport.
var ErrNoBase = errors.New("netfilter: no base transport")

// Filter is an http.RoundTripper set as the library clients' Transport. The field names are binding: the guard allows the
// previous Transport to be read only as the Base value of a Filter literal (guard.BaseReadOnlyIn). RoundTrip runs concurrently
// for parallel requests, so OnRefused is called concurrently and must be goroutine-safe; Allowed must not change after the
// Filter is installed.
//
// OnStatus, when set, gets the escaped path and the status code of every response Base returned (a WebSocket handshake answered
// with 499, for example). It runs on the caller's goroutine, concurrently, and must not block on the library.
type Filter struct {
	Base      http.RoundTripper
	Allowed   []Rule
	OnRefused func()
	OnStatus  func(path string, code int)
}

// RoundTrip passes an allowed request to Base unchanged and refuses every other one with ErrRefused, closing its body (the
// RoundTripper contract) and calling OnRefused when it is set. A nil Filter refuses with ErrNoBase.
func (f *Filter) RoundTrip(r *http.Request) (*http.Response, error) {
	if f == nil {
		closeBody(r)
		return nil, ErrNoBase
	}
	if !f.allows(r) {
		closeBody(r)
		if f.OnRefused != nil {
			f.OnRefused()
		}
		return nil, ErrRefused
	}
	if f.Base == nil {
		closeBody(r)
		return nil, ErrNoBase
	}
	resp, err := f.Base.RoundTrip(r)
	if resp != nil && f.OnStatus != nil {
		f.OnStatus(r.URL.EscapedPath(), resp.StatusCode)
	}
	return resp, err
}

func (f *Filter) allows(r *http.Request) bool {
	u := r.URL
	if u == nil || u.Scheme != schemeHTTPS || u.Opaque != "" {
		return false
	}
	if port := u.Port(); port != "" && port != portHTTPS {
		return false
	}
	if hasDotSegment(u.Path) {
		return false
	}
	host, path := strings.ToLower(u.Hostname()), u.EscapedPath()
	for _, rule := range f.Allowed {
		if rule.matches(host, r.Method, path) {
			return true
		}
	}
	return false
}

func hasDotSegment(path string) bool {
	for _, segment := range strings.Split(path, segmentSep) {
		if segment == dotSegment || segment == dotDot {
			return true
		}
	}
	return false
}

func closeBody(r *http.Request) {
	if r.Body != nil {
		_ = r.Body.Close()
	}
}
