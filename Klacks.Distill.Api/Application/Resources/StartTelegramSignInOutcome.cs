// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The result of a sign-in start. <see cref="Completion"/> is set with <see cref="StartTelegramSignInResult.Completed"/>, when Telegram
/// answered the code request with a finished authorization and the sign-in was completed (or refused) at once.
/// </summary>
public sealed record StartTelegramSignInOutcome(
    StartTelegramSignInResult Result,
    TelegramSignInStarted? Started = null,
    TelegramSignInRefusal? Refusal = null,
    int? RetryAfterSeconds = null,
    SubmitTelegramSignInOutcome? Completion = null);
