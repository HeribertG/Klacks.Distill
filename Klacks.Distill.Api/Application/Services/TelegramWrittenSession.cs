// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// What a completed Telegram sign-in wrote (or set out to write) for its account: the Telegram user id, the session bytes and the
/// protected secret, so the later save after disposal can compare the bytes and make its write conditional on that secret. A class,
/// not a record, so its text form shows nothing.
/// </summary>
/// <param name="telegramUserId">The signed-in Telegram user id</param>
/// <param name="bytes">The session bytes that were protected</param>
/// <param name="protectedSecret">The protected stored secret</param>
internal sealed class TelegramWrittenSession(string telegramUserId, byte[] bytes, string protectedSecret)
{
    public string TelegramUserId { get; } = telegramUserId;

    public byte[] Bytes { get; } = bytes;

    public string ProtectedSecret { get; } = protectedSecret;
}
