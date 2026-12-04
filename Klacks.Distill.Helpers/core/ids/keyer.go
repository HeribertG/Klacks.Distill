// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Package ids builds the opaque keyed ids of the contract (section 6): base32(HMAC-SHA256(idKey, network:canonicalId))[:26].
package ids

import (
	"crypto/hmac"
	"crypto/sha256"
	"encoding/base32"
)

const keyLength = 26

var encoding = base32.StdEncoding.WithPadding(base32.NoPadding)

func Key(idKey []byte, network, canonicalID string) string {
	mac := hmac.New(sha256.New, idKey)
	mac.Write([]byte(network + ":" + canonicalID))
	return encoding.EncodeToString(mac.Sum(nil))[:keyLength]
}
