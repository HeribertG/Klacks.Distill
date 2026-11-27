// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using TL;
using WTelegram;

namespace Klacks.Distill.Tests.Telegram;

/// <summary>
/// A WTelegram client for the T0 spike that never reaches the network: <see cref="Invoke{T}"/> records the request object and
/// answers from <see cref="Answers"/> (by request type) or with the default value, and the socket factory throws.
/// </summary>
internal sealed class RecordingTelegramClient : Client
{
    internal RecordingTelegramClient(Func<string, string?> config)
        : base(what => config(what)!, null, _ => { })
    {
        TcpHandler = (_, _) => throw new InvalidOperationException("The spike never opens a socket.");
    }

    internal List<object> Requests { get; } = [];

    internal Dictionary<Type, object> Answers { get; } = [];

    public override Task<T> Invoke<T>(IMethod<T> query)
    {
        Requests.Add(query);
        return Task.FromResult(Answers.TryGetValue(query.GetType(), out var answer) ? (T)answer : default!);
    }
}
