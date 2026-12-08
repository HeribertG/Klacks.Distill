// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Presentation.Vault;

/// <summary>
/// The device-token sign-in scheme of the vault extension: its registered <see cref="Name"/> and the <see cref="Bearer"/> word of the
/// <c>Authorization</c> header and of the <c>WWW-Authenticate</c> answer.
/// </summary>
public static class VaultDeviceScheme
{
    public const string Name = "DistillVaultDevice";
    public const string Bearer = "Bearer";
}
