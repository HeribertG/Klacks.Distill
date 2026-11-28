// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// One message slot Telegram returned, before mapping: its id and its date (UTC; <see cref="DateTime.MinValue"/> when the slot carries
/// none, for example an empty slot of a deleted message).
/// </summary>
/// <param name="Id">The message id of the slot</param>
/// <param name="DateUtc">The slot's date, or <see cref="DateTime.MinValue"/></param>
public sealed record TelegramMessageSlot(int Id, DateTime DateUtc);
