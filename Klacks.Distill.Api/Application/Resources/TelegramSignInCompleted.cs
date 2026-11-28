// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <param name="AccountId">The new or renewed account</param>
/// <param name="Renewed">True when an existing account got a new session</param>
/// <param name="DisplayName">The account's name in Distill</param>
public sealed record TelegramSignInCompleted(Guid AccountId, bool Renewed, string DisplayName);
