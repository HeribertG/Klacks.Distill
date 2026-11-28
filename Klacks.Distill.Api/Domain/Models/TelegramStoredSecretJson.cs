// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// The JSON shape of <see cref="TelegramStoredSecret"/> (property names <c>apiHash</c> and <c>session</c>). A class, not a record, so
/// its text form never shows either value.
/// </summary>
/// <param name="apiHash">The user's own api_hash</param>
/// <param name="session">The library's session bytes, base64</param>
internal sealed class TelegramStoredSecretJson(string apiHash, string session)
{
    [JsonPropertyName("apiHash")]
    public string ApiHash { get; } = apiHash;

    [JsonPropertyName("session")]
    public string Session { get; } = session;
}
