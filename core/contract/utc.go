// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package contract

import "time"

const utcLayout = "2006-01-02T15:04:05Z"

// FormatUTC writes a time in the one form the contract's utc pattern accepts from this helper: UTC, whole seconds, Z.
func FormatUTC(t time.Time) string { return t.UTC().Truncate(time.Second).Format(utcLayout) }
