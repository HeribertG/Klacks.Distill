// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// A device code sign-in between its start and its end, held only in memory. The device code never leaves the server; the API
/// refers to the sign-in by <see cref="Id"/>. A class, not a record, so that its text form never shows the device code.
/// <see cref="AccountId"/> is the account whose sign-in is renewed, or null for a new account. <see cref="IconKey"/> is the icon
/// chosen at the start for a new account (null for none or for a renewal); it goes to the account that completion creates.
/// <see cref="Purpose"/> says whether it signs in the mailbox or sets up the open links; an open-link sign-in always has an
/// <see cref="AccountId"/>.
/// </summary>
public sealed class PendingMicrosoftSignIn
{
    public Guid Id { get; init; }

    public string DeviceCode { get; init; } = string.Empty;

    public string DisplayName { get; init; } = string.Empty;

    public string MailboxAddress { get; init; } = string.Empty;

    public Guid? AccountId { get; init; }

    public string? IconKey { get; init; }

    public MicrosoftSignInPurpose Purpose { get; init; }

    public DateTime ExpiresUtc { get; init; }

    public int IntervalSeconds { get; set; }

    public DateTime NextPollUtc { get; set; }
}
