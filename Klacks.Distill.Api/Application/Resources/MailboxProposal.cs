// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// What the mailboxes page proposes for an address. The user confirms (or corrects) it before any credential is sent to the host.
/// <paramref name="Host"/>, <paramref name="Port"/> and <paramref name="UseSsl"/> are null for <see cref="MailboxProposalKind.Microsoft"/>
/// (the sign-in fixes the server) and for <see cref="MailboxProposalKind.Unsupported"/> (a provider Distill cannot read, named in
/// <paramref name="ProviderName"/>). <see cref="MailboxProposalSource.Derived"/> is a guess; <see cref="MailboxProposalSource.MailExchanger"/>
/// was recognised from the mail exchanger records of the domain.
/// </summary>
/// <param name="Address">The address as sent</param>
/// <param name="Domain">Its domain, lower case ASCII (international names converted)</param>
/// <param name="Kind">Microsoft sign-in, IMAP with a password, or a provider Distill cannot read</param>
/// <param name="Source">Where the proposal comes from: the built-in table, the mail exchanger records, or a guess (Derived)</param>
/// <param name="ProviderName">Name of the recognised provider, otherwise null</param>
/// <param name="Host">Proposed IMAP server, null for the Microsoft sign-in</param>
/// <param name="Port">Proposed port, null for the Microsoft sign-in</param>
/// <param name="UseSsl">Whether to use implicit TLS, null for the Microsoft sign-in</param>
/// <param name="UserName">Proposed user name, the address</param>
/// <param name="AppPasswordLikely">True when the provider usually wants an app password instead of the normal password</param>
/// <param name="MicrosoftSignInConfigured">Whether the Microsoft sign-in is configured on this installation</param>
public sealed record MailboxProposal(
    string Address,
    string Domain,
    MailboxProposalKind Kind,
    MailboxProposalSource Source,
    string? ProviderName,
    string? Host,
    int? Port,
    bool? UseSsl,
    string UserName,
    bool AppPasswordLikely,
    bool MicrosoftSignInConfigured);
