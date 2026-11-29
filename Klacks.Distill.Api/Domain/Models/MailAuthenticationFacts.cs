// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// The plain facts of a mail's authentication headers, in header order: the normalised domain of every From mailbox (null for one
/// that could not be read), every Authentication-Results field up to the reader's limit, the authserv-id of every
/// ARC-Authentication-Results field (null when unparseable), whether more fields than the limit were present, and the lower-case
/// names (never the values) of all header fields, so a provider row can require some to be absent (null when not read: such facts
/// never pass a row that requires absences). Never stored, logged or put into a prompt; the string form shows counts only.
/// </summary>
public sealed record MailAuthenticationFacts(
    IReadOnlyList<string?> FromDomains,
    IReadOnlyList<AuthenticationResultsFact> Fields,
    IReadOnlyList<string?> ArcAuthServIds,
    bool TooManyFields,
    IReadOnlySet<string>? HeaderNames = null)
{
    private const string MemberSeparator = ", ";
    private const string Assignment = " = ";

    public static MailAuthenticationFacts None { get; } = new([], [], [], false);

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(FromDomains)).Append(Assignment).Append(FromDomains.Count).Append(MemberSeparator)
            .Append(nameof(Fields)).Append(Assignment).Append(Fields.Count).Append(MemberSeparator)
            .Append(nameof(ArcAuthServIds)).Append(Assignment).Append(ArcAuthServIds.Count).Append(MemberSeparator)
            .Append(nameof(TooManyFields)).Append(Assignment).Append(TooManyFields);
        return true;
    }
}
