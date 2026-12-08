// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Presentation.Vault;

/// <summary>
/// The authorization policy of the vault's device routes: only the scheme <see cref="VaultClaimTypes.Scheme"/>, an authenticated
/// principal and the device-id claim. The owner's session cookie does not count there.
/// </summary>
public static class VaultPolicies
{
    public const string Device = "DistillVaultDevicePolicy";
}
