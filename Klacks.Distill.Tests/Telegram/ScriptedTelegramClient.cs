// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Telegram;
using TL;

namespace Klacks.Distill.Tests.Telegram;

/// <summary>
/// The real read-only client with its real allow-list, but what passes the allow-list is answered by a <see cref="TelegramScript"/>
/// instead of the network, and connecting only counts. The socket factory throws, so nothing can reach Telegram.
/// </summary>
internal sealed class ScriptedTelegramClient : ReadOnlyTelegramClient
{
    internal const int TestApiId = 12345;
    internal const string TestApiHash = "0123456789abcdef0123456789abcdef";
    internal const string TestAppVersion = "test";

    private readonly TelegramScript _script;

    internal ScriptedTelegramClient(
        TelegramScript script, TelegramConnectionPurpose purpose, Action<byte[]>? saveSession = null, byte[]? session = null)
        : base(new TelegramClientConfig(TestApiId, TestApiHash, TestAppVersion), session, saveSession ?? (_ => { }), purpose)
    {
        _script = script;
        TcpHandler = (_, _) => throw new InvalidOperationException("A test never opens a socket to Telegram.");
    }

    public override Task ConnectReadOnlyAsync()
    {
        _script.Connects++;
        return Task.CompletedTask;
    }

    protected override Task<T> SendAllowedAsync<T>(IMethod<T> query) => _script.ReplyAsync(query);
}
