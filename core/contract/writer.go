// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package contract

import (
	"encoding/json"
	"errors"
	"io"
	"sync"
)

var ErrLineTooLong = errors.New("line too long")

// Writer writes one JSON object per LF-terminated line to stdout; safe for concurrent use; refuses lines over the limit.
type Writer struct {
	mu sync.Mutex
	w  io.Writer
}

func NewWriter(w io.Writer) *Writer { return &Writer{w: w} }

func (w *Writer) Write(v any) error {
	body, err := json.Marshal(v)
	if err != nil {
		return err
	}
	if len(body)+1 > MaxLineBytes {
		return ErrLineTooLong
	}
	w.mu.Lock()
	defer w.mu.Unlock()
	_, err = w.w.Write(append(body, '\n'))
	return err
}
