// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package main

import (
	"runtime/debug"
	"strings"
	"time"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/contract"
)

const (
	helperVersion  = "0.1.0"
	libraryModule  = "go.mau.fi/mautrix-signal"
	unknownBuilt   = "1970-01-01T00:00:00Z"
	shortCommitLen = 7
	vcsTimeKey     = "vcs.time"
)

// buildFacts reads the library version and the commit time from the build info; builtUtc is the commit time (K11).
func buildFacts() (library, built string) {
	library, built = libraryModule+" unknown", unknownBuilt
	info, ok := debug.ReadBuildInfo()
	if !ok {
		return
	}
	for _, dep := range info.Deps {
		if dep.Path == libraryModule {
			version := dep.Version
			if i := strings.LastIndex(version, "-"); i >= 0 && len(version)-i-1 >= shortCommitLen {
				version = version[i+1 : i+1+shortCommitLen]
			}
			library = libraryModule + " " + version
		}
	}
	for _, s := range info.Settings {
		if s.Key == vcsTimeKey {
			if t, err := time.Parse(time.RFC3339, s.Value); err == nil {
				built = contract.FormatUTC(t)
			}
		}
	}
	return
}
