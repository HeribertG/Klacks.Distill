// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace Klacks.Distill.Api.Infrastructure.OwnerNotifications;

/// <summary>
/// The envelope of every answer of the bot service: whether the call worked, its result, and the flood wait of a refusal. The
/// refusal's description text is deliberately not read.
/// </summary>
/// <param name="Ok">True when the call worked</param>
/// <param name="Result">The result of the call</param>
/// <param name="Parameters">The extra parameters of a refusal</param>
internal sealed record TelegramBotAnswer<T>(
    [property: JsonPropertyName("ok")] bool? Ok,
    [property: JsonPropertyName("result")] T? Result,
    [property: JsonPropertyName("parameters")] TelegramBotErrorParameters? Parameters)
{
    public override string ToString() => nameof(TelegramBotAnswer<T>);
}
