// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The answer to an exchange of a pairing code: how it ended and, only when the device was paired, the device token, shown once.
/// </summary>
/// <param name="Result">The kind of outcome</param>
/// <param name="Issued">The new device and its token, only when paired</param>
public sealed record ExchangeVaultPairingCodeOutcome(ExchangeVaultPairingCodeResult Result, VaultDeviceTokenIssued? Issued);
