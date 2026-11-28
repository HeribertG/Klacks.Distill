// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Telegram;

/// <summary>
/// One item a chat cursor met in this pass, by message id: a candidate (its external id), an item skipped by a rule (null), or a block
/// (an empty external id, never handled) that keeps the cursor where it is.
/// </summary>
internal sealed record TelegramProgressItem(int MessageId, DateTime DateUtc, string? ExternalId);
