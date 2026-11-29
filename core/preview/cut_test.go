// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package preview

import (
	"strings"
	"testing"
	"unicode/utf8"
)

func TestCut(t *testing.T) {
	cases := []struct {
		name, in   string
		max, runes int
	}{
		{"short", "Hallo", 600, 5},
		{"umlauts cut by runes", strings.Repeat("ä", 700), 600, 600},
		{"emoji kept whole", strings.Repeat("👍", 601), 600, 600},
		{"invalid utf8 repaired", "a\xffb", 600, 3},
	}
	for _, c := range cases {
		t.Run(c.name, func(t *testing.T) {
			got := Cut(c.in, c.max)
			if !utf8.ValidString(got) || utf8.RuneCountInString(got) != c.runes {
				t.Fatalf("got %d runes, valid=%v", utf8.RuneCountInString(got), utf8.ValidString(got))
			}
		})
	}
}
