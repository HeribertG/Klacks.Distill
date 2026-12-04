// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package contracttest

import (
	"encoding/json"
	"io/fs"
	"reflect"
	"strings"
	"testing"

	fixtures "github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/contract"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/session/sessiontest"
)

const expectedFixtureCount = 17

func TestEveryFixtureLineIsValidForItsDirection(t *testing.T) {
	toHelper := Schema(t, "distill-to-helper.schema.json")
	toDistill := Schema(t, "helper-to-distill.schema.json")
	names, _ := fs.Glob(fixtures.Files, "helper-contract/fixtures/*.jsonl")
	if len(names) != expectedFixtureCount {
		t.Fatalf("expected %d fixtures, got %d", expectedFixtureCount, len(names))
	}
	for _, path := range names {
		for i, step := range Load(t, strings.TrimPrefix(path, "helper-contract/fixtures/")) {
			s := toHelper
			if step.From == "helper" {
				s = toDistill
			}
			if err := Valid(s, step.Msg); err != nil {
				t.Errorf("%s line %d: %v", path, i+1, err)
			}
		}
	}
}

func TestEveryInvalidFileIsRefused(t *testing.T) {
	toHelper := Schema(t, "distill-to-helper.schema.json")
	toDistill := Schema(t, "helper-to-distill.schema.json")
	names, _ := fs.Glob(fixtures.Files, "helper-contract/invalid/*.json")
	if len(names) == 0 {
		t.Fatal("no invalid files found")
	}
	for _, path := range names {
		raw, _ := fixtures.Files.ReadFile(path)
		s := toDistill
		if strings.Contains(path, "/distill.") {
			s = toHelper
		}
		if Valid(s, raw) == nil {
			t.Errorf("%s was accepted", path)
		}
	}
}

// replay plays a fixture against the engine with a scripted fake; every helper line must equal the fixture's and be valid.
func replay(t *testing.T, name string, fake *sessiontest.Fake, prelude bool, limit int) {
	t.Helper()
	toDistill := Schema(t, "helper-to-distill.schema.json")
	steps := Load(t, name)
	if limit > 0 {
		steps = steps[:limit]
	}
	h := sessiontest.Start(t, fake, helloOf(steps), quietTimer)
	if prelude {
		h.Next()
		h.Send(preludeStart)
		h.Next()
	}
	for i, step := range steps {
		if step.From == "distill" {
			h.Send(string(step.Msg))
			continue
		}
		if Type(step.Msg) == "heartbeat" {
			h.Ticks <- sessiontest.FixedNow
		}
		got := h.Next()
		raw, _ := json.Marshal(got)
		if err := Valid(toDistill, raw); err != nil {
			t.Fatalf("%s line %d: the helper wrote an invalid line %s: %v", name, i+1, raw, err)
		}
		var want map[string]any
		_ = json.Unmarshal(step.Msg, &want)
		if !reflect.DeepEqual(got, want) {
			t.Fatalf("%s line %d:\n got  %s\n want %s", name, i+1, raw, step.Msg)
		}
		if Type(step.Msg) == "heartbeat" {
			fake.Release("heartbeat")
		}
	}
}
