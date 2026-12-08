// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Options;

namespace Klacks.Distill.Api.Application.OwnerNotifications;

/// <summary>
/// The address a message links into Distill with, decided by the installation alone: nobody sets it, not a request and not the web
/// UI (a signed-in stranger could otherwise point every later link at a host of his own, and a reset would leave it standing). In the
/// internet mode it is the configured public origin; in the local mode it is the address Distill itself listens on
/// (<see cref="DeploymentOptions.ListeningAddress"/>: the first loopback address of <c>urls</c>, <c>http://127.0.0.1:5080</c> in the
/// shipped setup), or no link when there is none. A value stored in the old <c>LinkBaseUrl</c> column is never read.
/// </summary>
public static class EffectiveLinkBaseUrl
{
    /// <param name="deployment">The deployment mode, the public origin and the address Distill listens on</param>
    /// <returns>The address the links use, or null for no link (the local mode without a loopback address)</returns>
    public static string? Of(DeploymentOptions deployment) =>
        deployment.IsInternet ? deployment.NormalizedPublicOrigin : deployment.ListeningAddress;
}
