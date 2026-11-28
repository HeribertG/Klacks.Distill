// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// Messages of one call, in the order the method documents (history: ascending after mapping; search: newest first), with the users
/// the response named, and what Telegram really returned before mapping and filtering: <see cref="ReturnedCount"/> message slots, the
/// lowest and the highest of their positive ids (0 when it returned none), and <see cref="TotalCount"/>, the number of results Telegram
/// says the whole list holds (the count of a partial answer, the number of returned slots when it sent the whole list). A page that
/// maps to fewer messages than were asked for is therefore not the end of a list: only the returned count and ids say that.
/// </summary>
public sealed record TelegramMessagePage(
    IReadOnlyList<TelegramMessageInfo> Messages,
    IReadOnlyDictionary<long, TelegramUserInfo> Users,
    int ReturnedCount,
    int LowestReturnedId,
    int HighestReturnedId,
    int TotalCount);
