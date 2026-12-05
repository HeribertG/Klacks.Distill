// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package main

import (
	"bytes"
	"errors"
	"fmt"

	"go.mau.fi/mautrix-signal/pkg/libsignalgo"
	"go.mau.fi/mautrix-signal/pkg/signalmeow"
)

const (
	aesGcmSivNonceBytes  = 12
	aesGcmSivKeyBytes    = 32
	serializedPublicSize = 33
)

var selfTestMessage = []byte("distill-sm self-test")

// selfTest calls into libsignal_ffi without any network: identity key generation, signature and verification, key
// agreement in both directions, an AES-256-GCM-SIV round trip and the provisioning cipher's key pair.
func selfTest() error {
	identity, err := libsignalgo.GenerateIdentityKeyPair()
	if err != nil {
		return fmt.Errorf("generate identity key pair: %w", err)
	}
	signature, err := identity.GetPrivateKey().Sign(selfTestMessage)
	if err != nil {
		return fmt.Errorf("sign: %w", err)
	}
	valid, err := identity.GetPublicKey().Verify(selfTestMessage, signature)
	if err != nil {
		return fmt.Errorf("verify: %w", err)
	}
	if !valid {
		return errors.New("signature did not verify")
	}

	peer, err := libsignalgo.GeneratePrivateKey()
	if err != nil {
		return fmt.Errorf("generate private key: %w", err)
	}
	peerPublic, err := peer.GetPublicKey()
	if err != nil {
		return fmt.Errorf("derive public key: %w", err)
	}
	ownShared, err := identity.GetPrivateKey().Agree(peerPublic)
	if err != nil {
		return fmt.Errorf("agree: %w", err)
	}
	peerShared, err := peer.Agree(identity.GetPublicKey())
	if err != nil {
		return fmt.Errorf("agree (peer): %w", err)
	}
	if len(ownShared) < aesGcmSivKeyBytes || !bytes.Equal(ownShared, peerShared) {
		return errors.New("key agreement results differ")
	}

	aead, err := libsignalgo.NewAES256_GCM_SIV(ownShared[:aesGcmSivKeyBytes])
	if err != nil {
		return fmt.Errorf("aes-256-gcm-siv key: %w", err)
	}
	nonce := make([]byte, aesGcmSivNonceBytes)
	associated := []byte("distill-sm")
	sealed, err := aead.Encrypt(selfTestMessage, nonce, associated)
	if err != nil {
		return fmt.Errorf("aes-256-gcm-siv encrypt: %w", err)
	}
	opened, err := aead.Decrypt(sealed, nonce, associated)
	if err != nil {
		return fmt.Errorf("aes-256-gcm-siv decrypt: %w", err)
	}
	if !bytes.Equal(opened, selfTestMessage) {
		return errors.New("aes-256-gcm-siv round trip changed the message")
	}

	serialized, err := signalmeow.NewProvisioningCipher().GetPublicKey().Serialize()
	if err != nil {
		return fmt.Errorf("provisioning cipher key: %w", err)
	}
	if len(serialized) != serializedPublicSize {
		return fmt.Errorf("provisioning cipher key has %d bytes, want %d", len(serialized), serializedPublicSize)
	}

	fmt.Printf("libsignal %s\n", libsignalgo.Version)
	fmt.Println("self-test ok")
	return nil
}
