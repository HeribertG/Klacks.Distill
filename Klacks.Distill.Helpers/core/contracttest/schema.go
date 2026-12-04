// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Package contracttest loads Distill's contract fixtures and validates lines against its JSON schemas (tests only).
package contracttest

import (
	"bytes"
	"encoding/json"
	"testing"

	"github.com/santhosh-tekuri/jsonschema/v6"

	fixtures "github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/contract"
)

// Schema compiles one of the two contract schemas by file name.
func Schema(t *testing.T, name string) *jsonschema.Schema {
	t.Helper()
	raw, err := fixtures.Files.ReadFile("helper-contract/" + name)
	if err != nil {
		t.Fatal(err)
	}
	doc, err := jsonschema.UnmarshalJSON(bytes.NewReader(raw))
	if err != nil {
		t.Fatal(err)
	}
	c := jsonschema.NewCompiler()
	if err := c.AddResource(name, doc); err != nil {
		t.Fatal(err)
	}
	s, err := c.Compile(name)
	if err != nil {
		t.Fatal(err)
	}
	return s
}

// Valid returns nil when the JSON line satisfies the schema.
func Valid(s *jsonschema.Schema, line []byte) error {
	var v any
	if err := json.Unmarshal(line, &v); err != nil {
		return err
	}
	return s.Validate(v)
}
