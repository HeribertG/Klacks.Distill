// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Application.Assistant.Greeting;

/// <summary>
/// The body of a start greeting request. The string form shows nothing of it.
/// </summary>
/// <param name="Language">The language of the owner's interface: de, en, fr or it</param>
/// <param name="SinceUtc">The mark of the owner's last look at the dashboard; optional, replaced by 24 hours back when it is missing,
/// in the future or older than seven days</param>
public sealed record StartGreetingRequest(string? Language, DateTimeOffset? SinceUtc = null)
{
    private bool PrintMembers(StringBuilder builder) => false;
}
