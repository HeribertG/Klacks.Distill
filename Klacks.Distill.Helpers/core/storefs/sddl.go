// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Reader for the DACL part of an SDDL string: it decides whether only the current account and SYSTEM can be granted access.

package storefs

import "strings"

const (
	systemAlias       = "SY"
	systemSID         = "S-1-5-18"
	protectedFlag     = "P"
	inheritedAceFlag  = "ID"
	aclFlagCodeLength = 2
	aceSIDField       = 5
	aceFieldCount     = 6
	denyAce           = "D"
	denyObjectAce     = "OD"
	denyConditionAce  = "XD"
)

// privateDACL reads a DACL in SDDL form: protected (P), no inherited ACE, every allow ACE for the user's SID or SYSTEM.
// A file may inherit from its private folder, so allowInherited skips the protected and inherited checks.
func privateDACL(sddl, userSID string, allowInherited bool) bool {
	start := strings.Index(sddl, "D:")
	if start < 0 {
		return false
	}
	dacl := sddl[start+len("D:"):]
	if end := strings.Index(dacl, "S:"); end >= 0 {
		dacl = dacl[:end]
	}
	flags, _, _ := strings.Cut(dacl, "(")
	if !allowInherited && !strings.Contains(flags, protectedFlag) {
		return false
	}
	aces := topLevelGroups(dacl)
	if len(aces) == 0 {
		return false
	}
	for _, ace := range aces {
		fields := strings.Split(ace, ";")
		if len(fields) < aceFieldCount {
			return false
		}
		if !allowInherited && hasAceFlag(fields[1], inheritedAceFlag) {
			return false
		}
		switch fields[0] {
		case denyAce, denyObjectAce, denyConditionAce:
			continue
		}
		if sid := fields[aceSIDField]; sid != userSID && sid != systemAlias && sid != systemSID {
			return false
		}
	}
	return true
}

func hasAceFlag(flags, flag string) bool {
	for i := 0; i+aclFlagCodeLength <= len(flags); i += aclFlagCodeLength {
		if flags[i:i+aclFlagCodeLength] == flag {
			return true
		}
	}
	return false
}

// topLevelGroups returns the text inside every outermost pair of parentheses, so a condition with nested ones stays whole.
func topLevelGroups(s string) []string {
	var groups []string
	depth, from := 0, 0
	for i, r := range s {
		switch r {
		case '(':
			if depth == 0 {
				from = i + 1
			}
			depth++
		case ')':
			if depth == 0 {
				return nil
			}
			depth--
			if depth == 0 {
				groups = append(groups, s[from:i])
			}
		}
	}
	if depth != 0 {
		return nil
	}
	return groups
}
