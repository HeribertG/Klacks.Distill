// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// The JSON shape of <see cref="TelegramStoredSecret"/> (property names <c>apiHash</c>, <c>session</c> and, when known,
/// <c>authorization</c>; a value stored before the authorization id existed has none). A class, not a record, so its text form never
/// shows either value.
/// </summary>
/// <param name="apiHash">The user's own api_hash</param>
/// <param name="session">The library's session bytes, base64</param>
/// <param name="authorization">Distill's id of the sign-in that authorized the session, or null</param>
internal sealed class TelegramStoredSecretJson(string apiHash, string session, Guid? authorization = null)
{
    [JsonPropertyName("apiHash")]
    public string ApiHash { get; } = apiHash;

    [JsonPropertyName("session")]
    public string Session { get; } = session;

    [JsonPropertyName("authorization")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? Authorization { get; } = authorization;
}
