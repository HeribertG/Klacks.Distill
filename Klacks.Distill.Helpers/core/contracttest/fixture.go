// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Loader for the contract's fixture files: one JSON object per line with the sender and the message.

package contracttest

import (
	"bufio"
	"bytes"
	"encoding/json"
	"testing"

	fixtures "github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/contract"
)

const maxFixtureLineBytes = 70000

// Step is one fixture line: who wrote it and the raw message object.
type Step struct {
	From string          `json:"from"`
	Msg  json.RawMessage `json:"msg"`
}

// Load reads the named fixture file from the contract copy.
func Load(t *testing.T, name string) []Step {
	t.Helper()
	raw, err := fixtures.Files.ReadFile("helper-contract/fixtures/" + name)
	if err != nil {
		t.Fatal(err)
	}
	var steps []Step
	scanner := bufio.NewScanner(bytes.NewReader(raw))
	scanner.Buffer(make([]byte, 0, maxFixtureLineBytes), maxFixtureLineBytes)
	for scanner.Scan() {
		if len(bytes.TrimSpace(scanner.Bytes())) == 0 {
			continue
		}
		var s Step
		if err := json.Unmarshal(scanner.Bytes(), &s); err != nil {
			t.Fatal(err)
		}
		steps = append(steps, s)
	}
	return steps
}

// Type returns the t field of a raw message.
func Type(raw json.RawMessage) string {
	var v struct {
		T string `json:"t"`
	}
	_ = json.Unmarshal(raw, &v)
	return v.T
}
