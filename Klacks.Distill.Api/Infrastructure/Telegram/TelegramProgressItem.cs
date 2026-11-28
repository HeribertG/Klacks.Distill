// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Telegram;

/// <summary>
/// One item a chat cursor met in this pass, by message id and of an explicit <see cref="Kind"/>: a candidate (with its external id,
/// handled once it is delivered, already stored, or backlog beyond the budget), an item handled already (skipped by a rule, passed
/// over, a top message reached, mentions given up), or a block that is never handled and keeps the cursor where it is.
/// </summary>
internal sealed record TelegramProgressItem(int MessageId, DateTime DateUtc, TelegramProgressKind Kind, string? ExternalId = null);
