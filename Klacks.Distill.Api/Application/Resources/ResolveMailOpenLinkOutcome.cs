// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The outcome of one open-link request. The string form leaves the address out (a <c>webLink</c> carries the mail's item id, a
/// Gmail search link the Message-ID and the mailbox address).
/// </summary>
/// <param name="Result">Resolved, the note does not exist, or refused</param>
/// <param name="LinkKind">What the address shows, only when resolved</param>
/// <param name="Url">The checked address, only when resolved</param>
/// <param name="Refusal">Why nothing is offered, only when refused</param>
/// <param name="RetryAfterSeconds">The capped wait, only for <see cref="MailOpenLinkRefusal.GraphThrottled"/> and only when known</param>
public sealed record ResolveMailOpenLinkOutcome(
    ResolveMailOpenLinkResult Result,
    NoteOpenLinkKind? LinkKind = null,
    string? Url = null,
    MailOpenLinkRefusal? Refusal = null,
    int? RetryAfterSeconds = null)
{
    private const string MemberSeparator = ", ";
    private const string Assignment = " = ";

    public static ResolveMailOpenLinkOutcome Resolved(NoteOpenLink link) =>
        new(ResolveMailOpenLinkResult.Resolved, link.Kind, link.Url);

    public static ResolveMailOpenLinkOutcome NotFound() => new(ResolveMailOpenLinkResult.NoteNotFound);

    public static ResolveMailOpenLinkOutcome Refused(MailOpenLinkRefusal refusal, int? retryAfterSeconds = null) =>
        new(ResolveMailOpenLinkResult.Refused, Refusal: refusal, RetryAfterSeconds: retryAfterSeconds);

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Result)).Append(Assignment).Append(Result).Append(MemberSeparator)
            .Append(nameof(LinkKind)).Append(Assignment).Append(LinkKind).Append(MemberSeparator)
            .Append(nameof(Refusal)).Append(Assignment).Append(Refusal);
        return true;
    }
}
