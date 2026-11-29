// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Package contract exposes the byte copies of Distill's helper contract (schemas, fixtures, id vectors) to the tests.
package contract

import "embed"

//go:embed helper-contract.md helper-contract SOURCE SHA256SUMS GITBLOBS
var Files embed.FS
