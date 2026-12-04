// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package contract

import (
	"encoding/base64"
	"encoding/json"
	"errors"
	"regexp"
	"strconv"
	"strings"
	"unicode/utf8"
)

var (
	ErrUnknownCommand = errors.New("unknown command")
	ErrBadCommand     = errors.New("bad command")

	key32Pattern    = regexp.MustCompile(`^[A-Za-z0-9+/]{43}=$`)
	contractPattern = regexp.MustCompile(`^[0-9]{1,3}\.[0-9]{1,3}$`)
	phonePattern    = regexp.MustCompile(`^\+[0-9]{8,15}$`)
)

const (
	keyBytes        = 32
	maxStorePathLen = 1024
)

// Command is one Distill-to-helper line after validation. Keys are decoded; only the fields of its type are set.
type Command struct {
	T              string `json:"t"`
	Contract       string `json:"contract"`
	StorePath      string `json:"storePath"`
	StoreKeyText   string `json:"storeKey"`
	IDKeyText      string `json:"idKey"`
	DeviceName     string `json:"deviceName"`
	PreviewEnabled *bool  `json:"previewEnabled"`
	LogLevel       string `json:"logLevel"`
	Method         string `json:"method"`
	Phone          string `json:"phone"`
	Mode           string `json:"mode"`
	MaxSeconds     int    `json:"maxSeconds"`
	Seq            int64  `json:"seq"`
	Reason         string `json:"reason"`
	StoreKey       []byte `json:"-"`
	IDKey          []byte `json:"-"`
}

func DecodeCommand(line []byte) (Command, error) {
	var c Command
	if err := json.Unmarshal(line, &c); err != nil {
		return Command{}, ErrBadCommand
	}
	switch c.T {
	case CmdStart:
		if err := c.validateStart(); err != nil {
			return Command{}, err
		}
		return c, nil
	case CmdLink:
		if c.Method == LinkCode && phonePattern.MatchString(c.Phone) || c.Method == LinkQR && (c.Phone == "" || phonePattern.MatchString(c.Phone)) {
			return c, nil
		}
		return Command{}, ErrBadCommand
	case CmdConnect:
		if c.Mode == ModeStay {
			return c, nil
		}
		if c.Mode != ModeDrain || c.MaxSeconds < 0 || c.MaxSeconds > MaxDrainSeconds {
			return Command{}, ErrBadCommand
		}
		if c.MaxSeconds == 0 {
			c.MaxSeconds = DefaultDrainSeconds
		}
		return c, nil
	case CmdAck:
		if c.Seq < 1 {
			return Command{}, ErrBadCommand
		}
		return c, nil
	case CmdNack:
		if c.Seq < 1 || (c.Reason != NackInvalid && c.Reason != NackStorage && c.Reason != NackAccountGone) {
			return Command{}, ErrBadCommand
		}
		return c, nil
	case CmdConfigure:
		if c.PreviewEnabled == nil {
			return Command{}, ErrBadCommand
		}
		return c, nil
	case CmdCancelLink, CmdDisconnect, CmdStatus, CmdUnlink, CmdShutdown:
		return c, nil
	case "":
		return Command{}, ErrBadCommand
	default:
		return Command{}, ErrUnknownCommand
	}
}

func (c *Command) validateStart() error {
	if !contractPattern.MatchString(c.Contract) || majorOf(c.Contract) != Major {
		return ErrBadCommand
	}
	if c.StorePath == "" || len(c.StorePath) > maxStorePathLen || c.PreviewEnabled == nil {
		return ErrBadCommand
	}
	if n := utf8.RuneCountInString(c.DeviceName); n < 1 || n > MaxDeviceNameRunes {
		return ErrBadCommand
	}
	if c.LogLevel != LogWarning && c.LogLevel != LogError {
		return ErrBadCommand
	}
	var err error
	if c.StoreKey, err = decodeKey(c.StoreKeyText); err != nil {
		return ErrBadCommand
	}
	if c.IDKey, err = decodeKey(c.IDKeyText); err != nil {
		return ErrBadCommand
	}
	c.StoreKeyText, c.IDKeyText = "", ""
	return nil
}

func decodeKey(text string) ([]byte, error) {
	if !key32Pattern.MatchString(text) {
		return nil, ErrBadCommand
	}
	raw, err := base64.StdEncoding.DecodeString(text)
	if err != nil || len(raw) != keyBytes {
		return nil, ErrBadCommand
	}
	return raw, nil
}

func majorOf(version string) int {
	major, _, _ := strings.Cut(version, ".")
	n, err := strconv.Atoi(major)
	if err != nil {
		return -1
	}
	return n
}
