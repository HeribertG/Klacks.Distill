// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// What the user needs to finish a Microsoft sign-in. The device code stays on the server; <paramref name="SignInId"/> refers to it.
/// The string form leaves the user code out.
/// </summary>
/// <param name="SignInId">Id of the pending sign-in in Distill, for the complete call</param>
/// <param name="UserCode">The code to type on Microsoft's page</param>
/// <param name="VerificationUri">Microsoft's page for the code</param>
/// <param name="ExpiresUtc">After this time the code no longer works</param>
/// <param name="IntervalSeconds">Wait at least this long between two complete calls</param>
public sealed record MicrosoftSignInStarted(
    Guid SignInId, string UserCode, string VerificationUri, DateTime ExpiresUtc, int IntervalSeconds)
{
    private const string MemberSeparator = ", ";
    private const string Assignment = " = ";

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(SignInId)).Append(Assignment).Append(SignInId).Append(MemberSeparator)
            .Append(nameof(VerificationUri)).Append(Assignment).Append(VerificationUri).Append(MemberSeparator)
            .Append(nameof(ExpiresUtc)).Append(Assignment).Append(ExpiresUtc).Append(MemberSeparator)
            .Append(nameof(IntervalSeconds)).Append(Assignment).Append(IntervalSeconds);
        return true;
    }
}
