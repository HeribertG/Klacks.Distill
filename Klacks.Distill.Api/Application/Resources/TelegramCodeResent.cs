// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The body of a sent new code.
/// </summary>
/// <param name="ResendAfterSeconds">How long after this code the next one can be asked for</param>
public sealed record TelegramCodeResent(int ResendAfterSeconds);
