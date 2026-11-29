// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Package preview cuts text to a number of Unicode code points on a code-point boundary (design D17).
package preview

import "strings"

// Cut makes s valid UTF-8 and keeps at most max code points.
func Cut(s string, max int) string {
	s = strings.ToValidUTF8(s, "�")
	count := 0
	for index := range s {
		if count == max {
			return s[:index]
		}
		count++
	}
	return s
}
