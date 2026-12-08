// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Http;

namespace Klacks.Distill.Api.Presentation.Vault;

/// <summary>
/// The path rule of the vault's device routes: exactly the canonical prefix <c>/api/vault/device</c> and the paths below it, compared
/// ordinally and by whole segments, so <c>/API/vault/device</c>, <c>//api/vault/device</c>, <c>/api/vault/devices</c> and
/// <c>/api/vaultx</c> do not count. Only these paths are exempt from the request guard's cross-site and foreign-origin rules, because
/// they accept nothing but a device token in the <c>Authorization</c> header.
/// </summary>
public static class VaultRoutes
{
    public const string DevicePrefix = "/api/vault/device";
    public const string BearerScheme = "Bearer";
    public const string CatchAllTemplate = "{**rest}";
    public const int CatchAllOrder = 1000;

    /// <param name="path">The request path</param>
    public static bool IsDevicePath(PathString path) => path.StartsWithSegments(DevicePrefix, StringComparison.Ordinal);
}
