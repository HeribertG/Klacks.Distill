// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Infrastructure.Telegram;
using Microsoft.Extensions.Logging.Abstractions;

namespace Klacks.Distill.Tests.Telegram;

/// <summary>
/// Builds a <see cref="TelegramAccountSession"/> over a <see cref="FakeTelegram"/> for handler tests, with its own session lock unless
/// the test hands in a shared one.
/// </summary>
internal static class TelegramAccountSessions
{
    internal static TelegramAccountSession Create(
        FakeTelegram world,
        ISourceAccountRepository accounts,
        IMailboxCredentialResolver credentials,
        ISecretProtector protector,
        ITelegramSessionLock? sessionLock = null) =>
        new(
            accounts,
            credentials,
            new FakeTelegramConnectionFactory(world),
            sessionLock ?? new TelegramSessionLock(),
            new TelegramSessionKeeper(accounts, protector, NullLogger<TelegramSessionKeeper>.Instance),
            NullLogger<TelegramAccountSession>.Instance);
}
