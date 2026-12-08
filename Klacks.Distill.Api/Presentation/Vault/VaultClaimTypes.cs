// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Presentation.Vault;

/// <summary>
/// The name of the device-token sign-in scheme of the vault extension and the one claim a signed-in device carries: its device id. The
/// principal carries no name of the owner.
/// </summary>
public static class VaultClaimTypes
{
    public const string Scheme = "DistillVaultDevice";
    public const string DeviceId = "distill_vault_device_id";
}
