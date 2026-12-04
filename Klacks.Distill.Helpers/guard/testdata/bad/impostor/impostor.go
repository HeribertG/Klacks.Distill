// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Package impostor holds functions that carry the names of the three allowed places but are none of them: a plain function, a
// method of a type with the allowed receiver name in another package, and a method of another type.
package impostor

import (
	"context"

	"go.mau.fi/whatsmeow"
)

func unlinkDevice(ctx context.Context, cli *whatsmeow.Client) { _ = cli.Logout(ctx) }

func linkDevice(ctx context.Context, cli *whatsmeow.Client) { _, _ = cli.GetQRChannel(ctx) }

func forgetDevice(ctx context.Context, cli *whatsmeow.Client) { _ = cli.Store.Delete(ctx) }

type Adapter struct{}

func (*Adapter) unlinkDevice(ctx context.Context, cli *whatsmeow.Client) { _ = cli.Logout(ctx) }

func (*Adapter) linkDevice(ctx context.Context, cli *whatsmeow.Client) { _, _ = cli.GetQRChannel(ctx) }

func (*Adapter) forgetDevice(ctx context.Context, cli *whatsmeow.Client) { _ = cli.Store.Delete(ctx) }

type other struct{}

func (other) unlinkDevice(ctx context.Context, cli *whatsmeow.Client) { _ = cli.Logout(ctx) }

func (other) linkDevice(ctx context.Context, cli *whatsmeow.Client) { _, _ = cli.GetQRChannel(ctx) }

func (other) forgetDevice(ctx context.Context, cli *whatsmeow.Client) { _ = cli.Store.Delete(ctx) }
