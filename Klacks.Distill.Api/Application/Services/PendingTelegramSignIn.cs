// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// A Telegram sign-in between its start and its end, held only in memory (design 4.2): the live connection (its in-memory session),
/// api_id and api_hash, the normalised phone number and Telegram's <see cref="PhoneCodeHash"/>, the cleaned name and the icon key for a
/// new account, the account being renewed (or null) with the protected secret read from it at the start and that secret's authorization
/// id (so the completion can tell a rotation of that authorization from another renewal), when it expires, when the last code was
/// sent, the tries, the phase and whether Telegram already answered a resend with "no further delivery" (<see cref="NoFurtherDelivery"/>:
/// later resends are answered from it without a call). It never
/// holds the code or the two-step password. <see cref="Gate"/> serialises the steps of one sign-in; whoever disposes the connection
/// (end, cancel, expiry sweep) holds it. A class, not a record, so its text form shows nothing.
/// </summary>
public sealed class PendingTelegramSignIn
{
    public Guid Id { get; init; }

    public ITelegramConnection Connection { get; init; } = null!;

    public int ApiId { get; init; }

    public string ApiHash { get; init; } = string.Empty;

    public string PhoneNumber { get; init; } = string.Empty;

    public string PhoneCodeHash { get; set; } = string.Empty;

    public string DisplayName { get; init; } = string.Empty;

    public string? IconKey { get; init; }

    public Guid? AccountId { get; init; }

    public string? ReplacedProtectedSecret { get; init; }

    public Guid? ReplacedAuthorizationId { get; init; }

    public DateTime ExpiresUtc { get; init; }

    public DateTime CodeSentUtc { get; set; }

    public int CodeTries { get; set; }

    public int PasswordTries { get; set; }

    public TelegramSignInPhase Phase { get; set; }

    public bool NoFurtherDelivery { get; set; }

    public SemaphoreSlim Gate { get; } = new(1, 1);
}
