// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package main

import (
	"context"
	"errors"
	"fmt"
	"strings"
	"time"

	"github.com/rs/zerolog"

	"go.mau.fi/mautrix-signal/pkg/signalmeow"
)

const (
	provisioningURLPrefix = "sgnl://linkdevice?"
	provisioningTimeout   = 60 * time.Second
	probeDeviceName       = "distill-sm-probe" // used only when linking completes, which the probe never reaches
)

// provisioningCheck opens the provisioning websocket, waits for the device-link URL and stops right there: no store, no
// account, nothing is linked. Only the fixed prefix and "ok" are printed, so the URL never reaches a log.
func provisioningCheck() error {
	silent := zerolog.Nop()
	ctx, cancel := context.WithTimeout(silent.WithContext(context.Background()), provisioningTimeout)
	defer cancel()

	for resp := range signalmeow.PerformProvisioning(ctx, nil, probeDeviceName, false) {
		switch resp.State {
		case signalmeow.StateProvisioningURLReceived:
			if !strings.HasPrefix(resp.ProvisioningURL, provisioningURLPrefix) {
				return errors.New("device-link URL has an unexpected prefix")
			}
			fmt.Println(provisioningURLPrefix + " ok")
			return nil
		case signalmeow.StateProvisioningError:
			return errors.New("provisioning failed before the device-link URL")
		}
	}
	return errors.New("provisioning ended without a device-link URL")
}
