// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package headers

import (
	"bytes"
	"io/fs"
	"os"
	"path/filepath"
	"strings"
	"testing"
)

const spdxLine = "// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only\n"

func TestEveryGoFileStartsWithTheSpdxLine(t *testing.T) {
	root := filepath.Join("..", "..")
	var offenders []string
	err := filepath.WalkDir(root, func(path string, d fs.DirEntry, err error) error {
		if err != nil {
			return err
		}
		if d.IsDir() && (d.Name() == ".git" || d.Name() == "vendor") {
			return filepath.SkipDir
		}
		if d.IsDir() || !strings.HasSuffix(path, ".go") {
			return nil
		}
		content, err := os.ReadFile(path)
		if err != nil {
			return err
		}
		if !bytes.HasPrefix(content, []byte(spdxLine)) {
			offenders = append(offenders, path)
		}
		return nil
	})
	if err != nil {
		t.Fatal(err)
	}
	if len(offenders) > 0 {
		t.Fatalf("files without the SPDX first line: %v", offenders)
	}
}

func TestTheGuardSeesAFileWithoutHeader(t *testing.T) {
	if bytes.HasPrefix([]byte("package x\n"), []byte(spdxLine)) {
		t.Fatal("a file without header must not pass")
	}
}
