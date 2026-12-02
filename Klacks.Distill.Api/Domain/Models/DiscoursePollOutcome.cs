// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// The answer of one poll of a pending Discourse authorisation: its state, the seconds to wait when rate limited, and the authorised
/// attempt once the key was collected and its owner identified (then the state is still <see cref="DiscourseAuthorisationState.Pending"/>
/// and the handler decides between created, renewed, already existing and wrong account). Its string form shows the state only.
/// </summary>
/// <param name="State">The state of the attempt</param>
/// <param name="RetryAfterSeconds">Seconds to wait when rate limited</param>
/// <param name="Authorised">The authorised attempt, or null</param>
public sealed record DiscoursePollOutcome(
    DiscourseAuthorisationState State, int? RetryAfterSeconds = null, DiscourseAuthorisedAttempt? Authorised = null)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(State)).Append(" = ").Append(State);
        return true;
    }
}
