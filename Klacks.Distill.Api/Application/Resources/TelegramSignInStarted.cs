// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <param name="SignInId">Refers to the waiting sign-in in the next steps</param>
/// <param name="CodeDelivery">Where Telegram sent the code</param>
/// <param name="ExpiresUtc">When the waiting sign-in ends by itself</param>
/// <param name="ResendAfterSeconds">How long after this code a new one can be asked for</param>
public sealed record TelegramSignInStarted(Guid SignInId, TelegramCodeDelivery CodeDelivery, DateTime ExpiresUtc, int ResendAfterSeconds);
