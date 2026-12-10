// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// What Distill stored itself about one message and its account, from which an open link may be built: never message content.
/// The string form shows kind, account id, sign-in kind, open-link state, the declined choice and service authenticity only, never an address, a server, an id of the message
/// or a URL.
/// </summary>
/// <param name="Kind">Source kind of the account</param>
/// <param name="WorkspaceUrl">Stored workspace base URL (Slack), validated again by the builder, or null</param>
/// <param name="ExternalId">The external id of the message reference</param>
/// <param name="ThreadTs">Parent timestamp of a thread message, or null</param>
/// <param name="AccountId">The account of the message</param>
/// <param name="AuthKind">How the account signs in</param>
/// <param name="MailboxAddress">The account's login name (for a mailbox its address)</param>
/// <param name="MailHost">The account's stored server name</param>
/// <param name="InternetMessageId">The stored Message-ID of a mail, or null</param>
/// <param name="OpenLinkState">Whether the open link in Outlook is set up (Microsoft mailboxes only)</param>
/// <param name="ServiceAuthenticity">The service verdict stored on the reference at capture (Failed: a forged service mail)</param>
/// <param name="OpenLinksDeclined">The owner's "do not ask again" for the open links in Outlook (Microsoft mailboxes only)</param>
public sealed record NoteLinkSource(
    SourceKind Kind,
    string? WorkspaceUrl,
    string ExternalId,
    string? ThreadTs,
    Guid AccountId = default,
    SourceAuthKind AuthKind = SourceAuthKind.Password,
    string? MailboxAddress = null,
    string? MailHost = null,
    string? InternetMessageId = null,
    MailOpenLinkState OpenLinkState = MailOpenLinkState.NotSetUp,
    ServiceAuthenticity ServiceAuthenticity = ServiceAuthenticity.None,
    bool OpenLinksDeclined = false)
{
    private const string MemberSeparator = ", ";
    private const string Assignment = " = ";

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Kind)).Append(Assignment).Append(Kind).Append(MemberSeparator)
            .Append(nameof(AccountId)).Append(Assignment).Append(AccountId).Append(MemberSeparator)
            .Append(nameof(AuthKind)).Append(Assignment).Append(AuthKind).Append(MemberSeparator)
            .Append(nameof(OpenLinkState)).Append(Assignment).Append(OpenLinkState).Append(MemberSeparator)
            .Append(nameof(OpenLinksDeclined)).Append(Assignment).Append(OpenLinksDeclined).Append(MemberSeparator)
            .Append(nameof(ServiceAuthenticity)).Append(Assignment).Append(ServiceAuthenticity);
        return true;
    }
}
