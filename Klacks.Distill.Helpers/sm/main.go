// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Command distill-sm is a build probe for the planned Distill helper for the Signal network: it proves that the library and
// its native part (libsignal_ffi) link and run on a target. It never links an account, registers, receives or sends messages.
//
//	--self-test           offline: crosses the native boundary (keys, signature, key agreement, AES-GCM-SIV) and exits
//	--provisioning-check  network: asks the server for a device-link URL, prints only its prefix and "ok", never the URL
package main

import (
	"flag"
	"fmt"
	"os"
)

const (
	exitOK    = 0
	exitFail  = 1
	exitUsage = 2
)

func main() {
	selfTestFlag := flag.Bool("self-test", false, "offline check of the native library, exits 0 on success")
	provisioningFlag := flag.Bool("provisioning-check", false, "contacts the server and prints only the prefix of the device-link URL")
	flag.Parse()

	if flag.NArg() > 0 || *selfTestFlag == *provisioningFlag {
		fmt.Fprintln(os.Stderr, "usage: distill-sm --self-test | --provisioning-check")
		os.Exit(exitUsage)
	}

	run := selfTest
	if *provisioningFlag {
		run = provisioningCheck
	}
	if err := run(); err != nil {
		fmt.Fprintln(os.Stderr, "distill-sm:", err)
		os.Exit(exitFail)
	}
	os.Exit(exitOK)
}
