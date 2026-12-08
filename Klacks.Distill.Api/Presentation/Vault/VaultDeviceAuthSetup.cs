// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Authorization;

namespace Klacks.Distill.Api.Presentation.Vault;

/// <summary>
/// Registers the device-token scheme <see cref="VaultDeviceScheme.Name"/> without changing the default scheme (the owner's cookie stays
/// the fallback of every other route, and that fallback never runs this scheme), and the policy <see cref="VaultPolicies.Device"/>,
/// which accepts only this scheme with a device-id claim. The device controller requires the policy, so the owner's cookie never opens a
/// device route and a device token never opens any other route.
/// </summary>
public static class VaultDeviceAuthSetup
{
    public static IServiceCollection AddDistillVaultDeviceAuth(this IServiceCollection services)
    {
        services.AddAuthentication()
            .AddScheme<VaultDeviceSchemeOptions, VaultDeviceAuthenticationHandler>(VaultDeviceScheme.Name, configureOptions: null);
        services.AddAuthorization(options => options.AddPolicy(
            VaultPolicies.Device,
            new AuthorizationPolicyBuilder(VaultDeviceScheme.Name).RequireAuthenticatedUser().RequireClaim(VaultClaimTypes.DeviceId).Build()));
        return services;
    }
}
