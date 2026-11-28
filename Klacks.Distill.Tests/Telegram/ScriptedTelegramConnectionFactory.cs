// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Telegram;
using Microsoft.Extensions.Logging;

namespace Klacks.Distill.Tests.Telegram;

/// <summary>
/// Creates real <see cref="WTelegramConnection"/>s whose client is a <see cref="ScriptedTelegramClient"/> over one
/// <see cref="TelegramScript"/>, so an API test runs the real wrapper, its error mapping and its log lines without a network. The
/// scripted client ignores the request's stored session (test bytes would not load), and calls are not spaced.
/// </summary>
/// <param name="script">The canned answers</param>
/// <param name="logger">The wrapper's logger, from the API's container so its lines are captured</param>
internal sealed class ScriptedTelegramConnectionFactory(TelegramScript script, ILogger<WTelegramConnection> logger) : ITelegramConnectionFactory
{
    internal List<TelegramConnectionRequest> Requests { get; } = [];

    public ITelegramConnection Create(TelegramConnectionRequest request)
    {
        Requests.Add(request);
        return new WTelegramConnection(
            request,
            new TelegramCallPacer(TimeProvider.System, TimeSpan.Zero),
            logger,
            save => new ScriptedTelegramClient(script, request.Purpose, save));
    }
}
