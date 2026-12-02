// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json.Serialization;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The answer to one poll of a Discourse authorisation. <c>State</c> is one of the fixed words of
/// <see cref="Constants.DiscourseWireWords"/>. A member that does not apply to the state is left out of the JSON. Its string form shows
/// the state only, never the forum or the user name.
/// </summary>
/// <param name="State">The state word</param>
/// <param name="AccountId">The account, for created and renewed</param>
/// <param name="Forum">The normalised forum host, for created</param>
/// <param name="UserName">The owner's user name on the forum, for created</param>
/// <param name="RetryAfterSeconds">Seconds to wait before the next poll, for rate limited</param>
public sealed record DiscourseAuthorisationStatus(
    string State,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? AccountId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Forum = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? UserName = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? RetryAfterSeconds = null)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(State)).Append(" = ").Append(State);
        return true;
    }
}
