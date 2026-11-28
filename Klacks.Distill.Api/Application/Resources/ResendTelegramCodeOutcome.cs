// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The result of a resend. <see cref="State"/> is read from the store after the step.
/// </summary>
public sealed record ResendTelegramCodeOutcome(ResendTelegramCodeResult Result, int? RetryAfterSeconds = null, TelegramSignInState? State = null);
