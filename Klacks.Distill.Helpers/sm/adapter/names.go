// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Sender and group names for the mapper (plan E9): the local store first, the network at most once per sender and group a day.
// Parameters: l are the library reads (functions, so tests can replace them), now the clock of the caches.
package adapter

import (
	"context"
	"sync"
	"time"

	"github.com/google/uuid"
	"go.mau.fi/mautrix-signal/pkg/signalmeow/types"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/sm/mapper"
)

const (
	contactLookupInterval = 24 * time.Hour
	groupLabelTTL         = 24 * time.Hour
	groupFailureRetry     = 10 * time.Minute
	lookupTimeout         = 10 * time.Second
	namesCacheLimit       = 4096
)

// lookups are the library reads behind the names. recipient reads the local store only; contact may fetch the profile (unauthed
// socket, /v1/profile/<aci>); group may fetch the group (/v1/certificate/auth/group over the socket, GET /v2/groups over HTTP).
type lookups struct {
	recipient func(ctx context.Context, aci uuid.UUID) (*types.Recipient, error)
	contact   func(ctx context.Context, aci uuid.UUID) (*types.Recipient, error)
	group     func(ctx context.Context, groupID string) (string, error)
}

type groupEntry struct {
	label string
	until time.Time
}

type names struct {
	l   lookups
	now func() time.Time

	mu       sync.Mutex
	contacts map[uuid.UUID]time.Time
	groups   map[string]groupEntry
}

func newNames(l lookups, now func() time.Time) *names {
	return &names{l: l, now: now, contacts: map[uuid.UUID]time.Time{}, groups: map[string]groupEntry{}}
}

// local returns the sender's local recipient row; nil with the error when it cannot be read.
func (n *names) local(ctx context.Context, aci uuid.UUID) (*types.Recipient, error) {
	r, err := n.l.recipient(ctx, aci)
	if err != nil {
		return nil, err
	}
	return r, nil
}

// fill sets the names and the message request mark of v from the local row r; only when r has no name at all does it ask the
// network, at most once per sender a day. The group label is filled for a group message.
func (n *names) fill(ctx context.Context, v *mapper.View, aci uuid.UUID, r *types.Recipient) {
	v.MessageRequest = r.ProbablyMessageRequest()
	if !hasName(r) && n.contactDue(aci) {
		readCtx, cancel := context.WithTimeout(ctx, lookupTimeout)
		if fetched, err := n.l.contact(readCtx, aci); err == nil && fetched != nil {
			r = fetched
		}
		cancel()
	}
	if r != nil {
		v.ContactName = r.ContactName
		if v.ContactName == "" {
			v.ContactName = r.Nickname
		}
		v.ProfileName = r.Profile.Name
	}
	if v.GroupID != "" {
		v.GroupLabel = n.groupLabel(ctx, v.GroupID)
	}
}

func hasName(r *types.Recipient) bool {
	return r != nil && (r.ContactName != "" || r.Nickname != "" || r.Profile.Name != "")
}

func (n *names) contactDue(aci uuid.UUID) bool {
	now := n.now()
	n.mu.Lock()
	defer n.mu.Unlock()
	if at, ok := n.contacts[aci]; ok && now.Sub(at) < contactLookupInterval {
		return false
	}
	if len(n.contacts) >= namesCacheLimit {
		clear(n.contacts)
	}
	n.contacts[aci] = now
	return true
}

// groupLabel reads the group title at most once per group a day; a failed read is retried after ten minutes.
func (n *names) groupLabel(ctx context.Context, groupID string) string {
	now := n.now()
	n.mu.Lock()
	entry, known := n.groups[groupID]
	n.mu.Unlock()
	if known && now.Before(entry.until) {
		return entry.label
	}
	readCtx, cancel := context.WithTimeout(ctx, lookupTimeout)
	defer cancel()
	label, err := n.l.group(readCtx, groupID)
	until := now.Add(groupLabelTTL)
	if err != nil {
		label, until = "", now.Add(groupFailureRetry)
	}
	n.mu.Lock()
	if len(n.groups) >= namesCacheLimit {
		clear(n.groups)
	}
	n.groups[groupID] = groupEntry{label: label, until: until}
	n.mu.Unlock()
	return label
}

// ownName is the name the account shows for itself in the local store.
func ownName(r *types.Recipient) string {
	if r == nil {
		return ""
	}
	if r.Profile.Name != "" {
		return r.Profile.Name
	}
	if r.ContactName != "" {
		return r.ContactName
	}
	return r.Nickname
}
