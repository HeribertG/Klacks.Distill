// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The 422 body of a refused sign-in step: Distill's own kind, never Telegram's text.
/// </summary>
public sealed record TelegramSignInRefused(TelegramSignInRefusal Kind);
