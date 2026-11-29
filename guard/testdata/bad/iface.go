// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package bad

import (
	"context"

	"go.mau.fi/whatsmeow/types"
)

type presenceSender interface {
	SendPresence(ctx context.Context, state types.Presence) error
}

type harmless interface {
	NoLibraryTypeHasThisMethod()
}
