// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Package linereader reads LF-terminated lines of at most 65,536 bytes including the LF (contract section 1).
package linereader

import (
	"bufio"
	"errors"
	"io"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/contract"
)

var ErrLineTooLong = errors.New("line too long")

const bufferBytes = 4096

type Reader struct{ r *bufio.Reader }

func New(r io.Reader) *Reader { return &Reader{r: bufio.NewReaderSize(r, bufferBytes)} }

// ReadLine returns the next line without its LF. A partial last line counts as end of input.
func (l *Reader) ReadLine() ([]byte, error) {
	var line []byte
	for {
		chunk, err := l.r.ReadSlice('\n')
		if len(line)+len(chunk) > contract.MaxLineBytes {
			return nil, ErrLineTooLong
		}
		line = append(line, chunk...)
		switch {
		case err == nil:
			return line[:len(line)-1], nil
		case errors.Is(err, bufio.ErrBufferFull):
			continue
		case errors.Is(err, io.EOF):
			return nil, io.EOF
		default:
			return nil, err
		}
	}
}
