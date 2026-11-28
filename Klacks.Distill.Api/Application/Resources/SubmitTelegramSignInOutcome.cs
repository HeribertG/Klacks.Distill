// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The result of a sign-in step. <see cref="RemoteLogout"/> is set on a renewal: whether the session it replaced was ended at Telegram
/// (<see cref="RemoteLogoutResult.NotNeeded"/> for every other result).
/// </summary>
public sealed record SubmitTelegramSignInOutcome(
    SubmitTelegramSignInResult Result,
    TelegramSignInCompleted? Completed = null,
    TelegramSignInRefusal? Refusal = null,
    int? RetryAfterSeconds = null,
    RemoteLogoutResult RemoteLogout = RemoteLogoutResult.NotNeeded);
