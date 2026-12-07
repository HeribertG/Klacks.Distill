// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package contract

import (
	"bufio"
	"bytes"
	"crypto/sha1"
	"crypto/sha256"
	"encoding/hex"
	"fmt"
	"strings"
	"testing"
)

func TestEveryCopiedFileMatchesTheManifest(t *testing.T) {
	sums, err := Files.ReadFile("SHA256SUMS")
	if err != nil {
		t.Fatal(err)
	}
	scanner := bufio.NewScanner(bytes.NewReader(sums))
	count := 0
	for scanner.Scan() {
		hash, path, ok := strings.Cut(scanner.Text(), "  ")
		if !ok {
			t.Fatalf("bad manifest line %q", scanner.Text())
		}
		content, err := Files.ReadFile(path)
		if err != nil {
			t.Fatalf("%s: %v", path, err)
		}
		actual := sha256.Sum256(content)
		if hex.EncodeToString(actual[:]) != hash {
			t.Errorf("%s changed since the sync", path)
		}
		count++
	}
	if count != 30 {
		t.Fatalf("expected 30 contract files, got %d", count)
	}
}

func TestEveryCopyHasDistillsGitBlobID(t *testing.T) {
	blobs, err := Files.ReadFile("GITBLOBS")
	if err != nil {
		t.Fatal(err)
	}
	scanner := bufio.NewScanner(bytes.NewReader(blobs))
	count := 0
	for scanner.Scan() {
		want, path, _ := strings.Cut(scanner.Text(), "  ")
		content, err := Files.ReadFile(path)
		if err != nil {
			t.Fatalf("%s: %v", path, err)
		}
		h := sha1.New()
		fmt.Fprintf(h, "blob %d\x00", len(content))
		h.Write(content)
		if got := hex.EncodeToString(h.Sum(nil)); got != want {
			t.Errorf("%s is not byte-identical to Distill's blob %s", path, want)
		}
		count++
	}
	if count != 30 {
		t.Fatalf("expected 30 blob ids, got %d", count)
	}
}

func TestTheSourceIsThePinnedDistillCommit(t *testing.T) {
	source, _ := Files.ReadFile("SOURCE")
	if strings.TrimSpace(string(source)) != "36b1ef8a3e7fc5e6c4b9b04649e7fa69f2548959" {
		t.Fatalf("contract source is %q", source)
	}
}
