// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

public sealed record SubmitTelegramSignInOutcome(
    SubmitTelegramSignInResult Result,
    TelegramSignInCompleted? Completed = null,
    TelegramSignInRefusal? Refusal = null,
    int? RetryAfterSeconds = null);
