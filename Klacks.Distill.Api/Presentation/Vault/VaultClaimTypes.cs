// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Presentation.Vault;

/// <summary>
/// The one claim a device signed in by <see cref="VaultDeviceScheme"/> carries: its device id. The principal carries no name of the
/// owner.
/// </summary>
public static class VaultClaimTypes
{
    public const string DeviceId = "distill_vault_device_id";
}
