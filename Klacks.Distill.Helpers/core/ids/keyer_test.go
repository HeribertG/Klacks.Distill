// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package ids

import (
	"encoding/base64"
	"encoding/json"
	"testing"

	fixtures "github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/contract"
)

func TestTheDistillVectors(t *testing.T) {
	raw, err := fixtures.Files.ReadFile("helper-contract/id-key-vectors.json")
	if err != nil {
		t.Fatal(err)
	}
	var file struct {
		IDKey   string                                       `json:"idKey"`
		Vectors []struct{ Network, CanonicalID, Key string } `json:"vectors"`
	}
	if err := json.Unmarshal(raw, &file); err != nil {
		t.Fatal(err)
	}
	idKey, err := base64.StdEncoding.DecodeString(file.IDKey)
	if err != nil {
		t.Fatal(err)
	}
	if len(file.Vectors) != 5 {
		t.Fatalf("expected 5 vectors, got %d", len(file.Vectors))
	}
	for _, v := range file.Vectors {
		if got := Key(idKey, v.Network, v.CanonicalID); got != v.Key {
			t.Errorf("%s %s: got %s want %s", v.Network, v.CanonicalID, got, v.Key)
		}
	}
}
