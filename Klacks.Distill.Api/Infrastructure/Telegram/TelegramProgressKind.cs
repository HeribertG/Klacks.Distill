// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Telegram;

internal enum TelegramProgressKind
{
    Handled = 0,
    Candidate = 1,
    Block = 2,
}
