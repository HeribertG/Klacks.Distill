// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// One <c>method=result</c> of an Authentication-Results field, lower case, with the normalised domains of <c>header.from</c>,
/// <c>header.d</c> and of <c>header.i</c> (the part after "@"), and the <c>reason=</c> value only when it is a short token. Held in
/// memory during capture only; never stored, logged or put into a prompt. The string form shows method and result only.
/// </summary>
public sealed record AuthenticationMethodFact(
    string Method, string Result, string? HeaderFrom, string? HeaderD, string? HeaderIdentityDomain, string? Reason)
{
    private const string MemberSeparator = ", ";
    private const string Assignment = " = ";

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Method)).Append(Assignment).Append(Method).Append(MemberSeparator)
            .Append(nameof(Result)).Append(Assignment).Append(Result);
        return true;
    }
}
