// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// A service whose mails Distill recognises by the provider's verdict. <paramref name="Key"/> is stored on the reference;
/// <paramref name="DisplayName"/> is shown and never translated; <paramref name="ProvingDomains"/> are organisational domains whose
/// sub-domains belong too; <paramref name="NotificationSenders"/> are the exact addresses whose verified mails skip the bulk check;
/// <paramref name="EntryUrl"/> is the fixed https entry page of the service, opened from a verified service mail (checked with
/// curl on 2026-12-08).
/// </summary>
public sealed record KnownService(
    string Key,
    string DisplayName,
    IReadOnlyList<string> ProvingDomains,
    IReadOnlyList<EnforcingDmarcPolicy> EnforcingPolicies,
    IReadOnlyList<string> NotificationSenders,
    string NotificationSendersSource,
    DateOnly NotificationSendersCheckedOn,
    string EntryUrl);
