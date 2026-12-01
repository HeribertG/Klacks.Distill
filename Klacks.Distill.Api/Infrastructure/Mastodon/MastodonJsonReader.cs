// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace Klacks.Distill.Api.Infrastructure.Mastodon;

/// <summary>
/// Reads members of an untrusted JSON answer without ever throwing: a member that is missing or has another JSON type reads as
/// absent.
/// </summary>
internal static class MastodonJsonReader
{
    internal static JsonElement Child(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var child) ? child : default;

    internal static string? ReadString(JsonElement element, string name)
    {
        var child = Child(element, name);
        return child.ValueKind == JsonValueKind.String ? child.GetString() : null;
    }

    internal static bool ReadBool(JsonElement element, string name) => Child(element, name).ValueKind == JsonValueKind.True;
}
