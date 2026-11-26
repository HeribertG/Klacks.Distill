// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Mail;

internal static class ImapDefaults
{
    internal const string InboxFolder = "INBOX";
    internal const int InitialBackfillDays = 7;
    internal const int MaxMessagesPerPass = 50;
    internal const int MaxBodyChars = 20_000;
}
