// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// The JSON shape of <see cref="LinkedDeviceStoredSecret"/> (<c>storeKey</c>, <c>linkId</c>). A class, not a record, so its text form
/// never shows either value.
/// </summary>
/// <param name="storeKey">The store key, base64</param>
/// <param name="linkId">The id of the link that created the store</param>
internal sealed class LinkedDeviceStoredSecretJson(string storeKey, Guid linkId)
{
    [JsonPropertyName("storeKey")]
    public string StoreKey { get; } = storeKey;

    [JsonPropertyName("linkId")]
    public Guid LinkId { get; } = linkId;
}
