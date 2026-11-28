// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// Messages of one call, in the order the method documents (history: ascending after mapping; search: newest first), with the users
/// the response named.
/// </summary>
public sealed record TelegramMessagePage(IReadOnlyList<TelegramMessageInfo> Messages, IReadOnlyDictionary<long, TelegramUserInfo> Users);
