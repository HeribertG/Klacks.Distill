// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.DiscourseAuthorisation;

/// <summary>
/// The complete list of the four requests of the Discourse device authorisation: the probe of the user API key protocol (HEAD), the
/// public forum information (GET), the device code request and the poll (both POST with a JSON body). Nothing else may leave the
/// authorisation client (<see cref="DiscourseAuthorisationGuardHandler"/>).
/// </summary>
internal static class DiscourseAuthorisationRoutes
{
    internal const string Probe = "user-api-key/new";
    internal const string BasicInfo = "site/basic-info.json";
    internal const string Device = "user-api-key/device.json";
    internal const string Poll = "user-api-key/device/poll.json";

    internal static readonly IReadOnlyList<(HttpMethod Method, string Path)> All =
        [(HttpMethod.Head, Probe), (HttpMethod.Get, BasicInfo), (HttpMethod.Post, Device), (HttpMethod.Post, Poll)];
}
