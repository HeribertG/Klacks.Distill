// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// One Authentication-Results field of a mail: whether it could be parsed (a field that parses to neither an authserv-id nor a method
/// counts as unparsed), its authserv-id in lower case (null for Microsoft's form without one) and its methods. The string form shows
/// the parsed flag and the number of methods only.
/// </summary>
public sealed record AuthenticationResultsFact(bool Parsed, string? AuthServId, IReadOnlyList<AuthenticationMethodFact> Methods)
{
    private const string MemberSeparator = ", ";
    private const string Assignment = " = ";

    public static AuthenticationResultsFact Unparsed { get; } = new(false, null, []);

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Parsed)).Append(Assignment).Append(Parsed).Append(MemberSeparator)
            .Append(nameof(Methods)).Append(Assignment).Append(Methods.Count);
        return true;
    }
}
