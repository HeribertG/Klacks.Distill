// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Infrastructure.DiscourseAuthorisation;

/// <summary>
/// The checked answer of a device code request: the device code (64 hex, stays in the backend), the user code the owner compares in
/// the forum, the request token of the activation link when the forum gave one on the stored host, and the clamped lifetime and poll
/// interval. Its string form shows neither code nor the token.
/// </summary>
/// <param name="DeviceCode">The device code</param>
/// <param name="UserCode">The user code</param>
/// <param name="RequestToken">The activation link's request token, or null</param>
/// <param name="ExpiresInSeconds">Seconds the request lives, at most the attempt maximum</param>
/// <param name="IntervalSeconds">Seconds between two polls of the forum, at least the minimum</param>
internal sealed record DiscourseDeviceRequest(
    string DeviceCode, string UserCode, string? RequestToken, int ExpiresInSeconds, int IntervalSeconds)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(ExpiresInSeconds)).Append(" = ").Append(ExpiresInSeconds)
            .Append(", ").Append(nameof(IntervalSeconds)).Append(" = ").Append(IntervalSeconds);
        return true;
    }
}
