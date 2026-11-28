// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// What a Telegram account keeps encrypted in <c>source_account.protected_secret</c> (decision D7): the user's api_hash and the
/// library's session bytes (base64), as one JSON value that is protected as a whole, so a rotated session is stored with the same
/// compare-and-swap as a rotated Microsoft refresh token. A class, not a record, so its text form never shows either value.
/// </summary>
/// <param name="apiHash">The user's own api_hash</param>
/// <param name="sessionBase64">The library's session bytes, base64</param>
public sealed class TelegramStoredSecret(string apiHash, string sessionBase64)
{
    private static readonly JsonSerializerOptions Options = new() { DefaultIgnoreCondition = JsonIgnoreCondition.Never };

    public string ApiHash { get; } = apiHash;

    public string SessionBase64 { get; } = sessionBase64;

    public byte[] Session => Convert.FromBase64String(SessionBase64);

    public static TelegramStoredSecret From(string apiHash, byte[] session) => new(apiHash, Convert.ToBase64String(session));

    public string Serialize() => JsonSerializer.Serialize(new TelegramStoredSecretJson(ApiHash, SessionBase64), Options);

    public static bool TryParse(string? json, [NotNullWhen(true)] out TelegramStoredSecret? secret)
    {
        secret = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            var stored = JsonSerializer.Deserialize<TelegramStoredSecretJson>(json, Options);
            if (stored is null || string.IsNullOrWhiteSpace(stored.ApiHash) || string.IsNullOrWhiteSpace(stored.Session))
            {
                return false;
            }

            _ = Convert.FromBase64String(stored.Session);
            secret = new TelegramStoredSecret(stored.ApiHash, stored.Session);
            return true;
        }
        catch (Exception exception) when (exception is JsonException or FormatException)
        {
            return false;
        }
    }
}
