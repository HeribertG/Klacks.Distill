// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Infrastructure.Telegram;

/// <summary>
/// A chat of the scanned chat list that Distill reads: its dialog entry, its peer key and its label (the partner's name or the group's
/// title, cleaned; empty when Telegram gave none).
/// </summary>
internal sealed record TelegramChatEntry(TelegramDialog Dialog, string Key, string Label);
