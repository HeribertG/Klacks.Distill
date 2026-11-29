// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// What a linked-device account keeps encrypted in <c>source_account.protected_secret</c> (design D12, D14): the 256-bit key of the
/// helper's encrypted store and <see cref="LinkId"/>, the id of the link that created that store (the name of its folder). There is
/// no token: the device keys live inside the store, so removing the row destroys the only copy of the store key (crypto-shredding).
/// A class, not a record, so its text form never shows either value.
/// </summary>
/// <param name="storeKeyBase64">The store key, base64 of exactly <see cref="StoreKeyBytes"/> bytes</param>
/// <param name="linkId">The link that created the store; never empty</param>
public sealed class LinkedDeviceStoredSecret(string storeKeyBase64, Guid linkId)
{
    public const int StoreKeyBytes = 32;

    private const string BadKeyMessage = "A store key is exactly 32 bytes.";
    private const string EmptyLinkMessage = "A link id is never empty.";

    private static readonly JsonSerializerOptions Options = new() { DefaultIgnoreCondition = JsonIgnoreCondition.Never };

    public string StoreKeyBase64 { get; } = storeKeyBase64;

    public Guid LinkId { get; } = linkId;

    public byte[] StoreKey => Convert.FromBase64String(StoreKeyBase64);

    public static LinkedDeviceStoredSecret Create(byte[] storeKey, Guid linkId)
    {
        if (storeKey.Length != StoreKeyBytes)
        {
            throw new ArgumentException(BadKeyMessage, nameof(storeKey));
        }

        if (linkId == Guid.Empty)
        {
            throw new ArgumentException(EmptyLinkMessage, nameof(linkId));
        }

        return new LinkedDeviceStoredSecret(Convert.ToBase64String(storeKey), linkId);
    }

    public string Serialize() => JsonSerializer.Serialize(new LinkedDeviceStoredSecretJson(StoreKeyBase64, LinkId), Options);

    public static bool TryParse(string? json, [NotNullWhen(true)] out LinkedDeviceStoredSecret? secret)
    {
        secret = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            var stored = JsonSerializer.Deserialize<LinkedDeviceStoredSecretJson>(json, Options);
            if (stored is null || string.IsNullOrWhiteSpace(stored.StoreKey) || stored.LinkId == Guid.Empty
                || Convert.FromBase64String(stored.StoreKey).Length != StoreKeyBytes)
            {
                return false;
            }

            secret = new LinkedDeviceStoredSecret(stored.StoreKey, stored.LinkId);
            return true;
        }
        catch (Exception exception) when (exception is JsonException or FormatException)
        {
            return false;
        }
    }
}
