// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Options;

namespace Klacks.Distill.Api.Application.OwnerNotifications;

/// <summary>
/// The address a message links into Distill with. In the internet mode it is always the configured public origin and nobody can change
/// it from the web UI (a signed-in stranger could otherwise point every later link at a host of his own, and a reset would leave it
/// standing); a value stored earlier is ignored where it is read. In the local mode it is the address the owner saved.
/// </summary>
public static class EffectiveLinkBaseUrl
{
    /// <param name="deployment">The deployment mode and the public origin</param>
    public static bool IsFixed(DeploymentOptions deployment) => deployment.IsInternet;

    /// <param name="stored">The address the owner saved, or null</param>
    /// <param name="deployment">The deployment mode and the public origin</param>
    /// <returns>The address the links use, or null for no link</returns>
    public static string? Of(string? stored, DeploymentOptions deployment) =>
        IsFixed(deployment) ? deployment.NormalizedPublicOrigin : stored;
}
