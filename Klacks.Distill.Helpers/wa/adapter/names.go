// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package adapter

import (
	"context"
	"sync"
	"time"

	"go.mau.fi/whatsmeow"
	"go.mau.fi/whatsmeow/store"
	"go.mau.fi/whatsmeow/types"
)

const (
	groupLabelTTL     = 24 * time.Hour
	groupFailureRetry = 10 * time.Minute
	groupReadTimeout  = 10 * time.Second
)

// directory answers the questions the handler has about people and groups; the real one reads the library's local stores and,
// at most once per group and day, one group info (H7).
type directory interface {
	ContactName(ctx context.Context, j types.JID) (contact, business string)
	GroupName(ctx context.Context, j types.JID) string
	Canonical(j types.JID) string
}

// lookups are the library reads behind the directory, as functions so that tests can replace them. now is the clock of the
// group label cache.
type lookups struct {
	contact  func(ctx context.Context, j types.JID) (types.ContactInfo, error)
	pnForLID func(ctx context.Context, lid types.JID) (types.JID, error)
	lidForPN func(ctx context.Context, pn types.JID) (types.JID, error)
	group    func(ctx context.Context, j types.JID) (string, error)
	now      func() time.Time
}

func libraryLookups(cli *whatsmeow.Client) lookups {
	return lookups{
		contact: func(ctx context.Context, j types.JID) (types.ContactInfo, error) {
			return cli.Store.Contacts.GetContact(ctx, j)
		},
		pnForLID: func(ctx context.Context, lid types.JID) (types.JID, error) {
			return cli.Store.LIDs.GetPNForLID(ctx, lid)
		},
		lidForPN: func(ctx context.Context, pn types.JID) (types.JID, error) {
			return cli.Store.LIDs.GetLIDForPN(ctx, pn)
		},
		group: func(ctx context.Context, j types.JID) (string, error) {
			info, err := cli.GetGroupInfo(ctx, j)
			if err != nil {
				return "", err
			}
			return info.Name, nil
		},
		now: time.Now,
	}
}

type groupEntry struct {
	label string
	until time.Time
}

type whatsDirectory struct {
	ctx    context.Context
	l      lookups
	mu     sync.Mutex
	groups map[types.JID]groupEntry
}

func newDirectory(ctx context.Context, l lookups) *whatsDirectory {
	return &whatsDirectory{ctx: ctx, l: l, groups: map[types.JID]groupEntry{}}
}

// ContactName returns the saved name (full, else first) and the business name of a contact; a sender that WhatsApp addresses by
// LID is looked up under the phone number the LID belongs to when the LID itself is unknown.
func (d *whatsDirectory) ContactName(ctx context.Context, j types.JID) (string, string) {
	info := d.contactOf(ctx, j.ToNonAD())
	name := info.FullName
	if name == "" {
		name = info.FirstName
	}
	return name, info.BusinessName
}

func (d *whatsDirectory) contactOf(ctx context.Context, user types.JID) types.ContactInfo {
	if info, err := d.l.contact(ctx, user); err == nil && info.Found {
		return info
	}
	if user.Server == types.HiddenUserServer {
		if pn, err := d.l.pnForLID(ctx, user); err == nil && !pn.IsEmpty() {
			if info, err := d.l.contact(ctx, pn); err == nil && info.Found {
				return info
			}
		}
	}
	return types.ContactInfo{}
}

// GroupName reads the group label at most once per day and group (a failed read is retried after ten minutes), with a timeout, so
// that one slow answer cannot eat a drain window.
func (d *whatsDirectory) GroupName(ctx context.Context, j types.JID) string {
	now := d.l.now()
	d.mu.Lock()
	entry, known := d.groups[j]
	d.mu.Unlock()
	if known && now.Before(entry.until) {
		return entry.label
	}
	readCtx, cancel := context.WithTimeout(ctx, groupReadTimeout)
	defer cancel()
	label, err := d.l.group(readCtx, j)
	until := now.Add(groupLabelTTL)
	if err != nil {
		label, until = "", now.Add(groupFailureRetry)
	}
	d.mu.Lock()
	d.groups[j] = groupEntry{label: label, until: until}
	d.mu.Unlock()
	return label
}

// Canonical is the LID user when the LID map knows one for a phone-number JID, else the user itself (D11).
func (d *whatsDirectory) Canonical(j types.JID) string {
	user := j.ToNonAD()
	if user.Server == types.DefaultUserServer {
		if lid, err := d.l.lidForPN(d.ctx, user); err == nil && !lid.IsEmpty() {
			return lid.User
		}
	}
	return user.User
}

// setDeviceName gives the companion the name from the start line. Only the name changes: the platform type, the version and the
// history settings stay the library's defaults (guard: DeviceProps.Os = &name is the one allowed assignment). Which name the
// phone shows under "Linked devices" is measured in the supervised run (R2).
func setDeviceName(name string) {
	if name == "" {
		return
	}
	store.DeviceProps.Os = &name
}

func ownIDs(cli *whatsmeow.Client) Self {
	if cli == nil || cli.Store == nil {
		return Self{}
	}
	var own Self
	if cli.Store.ID != nil {
		own.PN = cli.Store.ID.ToNonAD()
	}
	own.LID = cli.Store.LID.ToNonAD()
	return own
}

func ownName(cli *whatsmeow.Client) string {
	if cli == nil || cli.Store == nil {
		return ""
	}
	return cli.Store.PushName
}
