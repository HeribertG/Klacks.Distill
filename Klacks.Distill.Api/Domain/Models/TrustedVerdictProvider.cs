// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// A mail provider whose own Authentication-Results field Distill trusts (design D3). <paramref name="ImapHost"/> is the account's
/// IMAP host, lower case. <paramref name="AuthServId"/> is the lower-case authserv-id of the provider's field, or null for
/// Microsoft's form without one. <paramref name="OwnArcAuthServId"/> is the authserv-id of the provider's own ARC set, which is no
/// sign of an intermediary (null: any ARC field withholds a warning). <paramref name="FailRequiresCompAuthFailReason"/> is the one
/// <c>compauth=fail</c> reason that must be present for a warning (Microsoft: <c>000</c>; null: no such condition).
/// <paramref name="AdmittedBy"/> names the supervised check and its date that admitted the row. <paramref name="AccountDomains"/>
/// limits the row to accounts whose address is at one of these domains (lower case; null = any account on the host): the same IMAP
/// host serves consumer and company accounts (Microsoft 365, Google Workspace) whose delivery paths a consumer check does not cover.
/// <paramref name="AbsentHeaders"/> are lower-case header names whose presence shows the mail did not come through the provider's own
/// inbound check (for example a collected or imported mail); any of them gives no verdict.
/// </summary>
public sealed record TrustedVerdictProvider(
    string ImapHost,
    string? AuthServId,
    string? OwnArcAuthServId,
    string? FailRequiresCompAuthFailReason,
    string AdmittedBy,
    IReadOnlyList<string>? AccountDomains = null,
    IReadOnlyList<string>? AbsentHeaders = null);
