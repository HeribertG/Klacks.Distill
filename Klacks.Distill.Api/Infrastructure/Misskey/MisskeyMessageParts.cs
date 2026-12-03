// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mastodon;

namespace Klacks.Distill.Api.Infrastructure.Misskey;

/// <summary>
/// The parts a Misskey note and a chat message have in common, read at the trust boundary and never throwing: the sender (cleaned
/// display name, else the user name, capped at <see cref="MisskeyDefaults.MaxSenderNameChars"/>; address <c>@user</c> for a local
/// user and <c>@user@host</c> for a remote one, capped at <see cref="FieldLimits.HostLength"/>; the bot flag), the time (read as UTC),
/// the text (a content warning and the text, each cut at <see cref="MisskeyDefaults.MaxRawChars"/> before it is cleaned, joined by a
/// line break and cut at <see cref="MisskeyDefaults.MaxBodyChars"/>; the markup stays text) and the preview label of an item that has
/// files and no text.
/// </summary>
internal static class MisskeyMessageParts
{
    private const char AtSign = '@';
    private const char LineBreak = '\n';

    /// <summary>
    /// Reads the sender from a packed user.
    /// </summary>
    /// <param name="user">The packed user (<c>UserLite</c>)</param>
    /// <returns>The sender, or null when the user has no usable name</returns>
    internal static Sender? SenderOf(JsonElement user)
    {
        var userName = TextSanitizer.CleanName(MastodonJsonReader.ReadString(user, MisskeyApiConstants.UserNameProperty), FieldLimits.NameLength);
        if (userName.Length == 0)
        {
            return null;
        }

        var host = TextSanitizer.CleanName(MastodonJsonReader.ReadString(user, MisskeyApiConstants.HostProperty), FieldLimits.HostLength);
        var address = host.Length == 0 ? $"{AtSign}{userName}" : $"{AtSign}{userName}{AtSign}{host}";
        var displayName = TextSanitizer.CleanName(
            MastodonJsonReader.ReadString(user, MisskeyApiConstants.DisplayNameProperty), MisskeyDefaults.MaxSenderNameChars);
        return new Sender(
            displayName.Length > 0 ? displayName : TextSanitizer.CleanName(userName, MisskeyDefaults.MaxSenderNameChars),
            TextSanitizer.CleanName(address, FieldLimits.HostLength),
            MastodonJsonReader.ReadBool(user, MisskeyApiConstants.BotProperty));
    }

    /// <summary>
    /// Joins the content warning and the text into the plain, cleaned and cut text of an item.
    /// </summary>
    /// <param name="warning">The content warning, or null</param>
    /// <param name="text">The text, or null</param>
    internal static string TextOf(string? warning, string? text)
    {
        var cleanedWarning = Cleaned(warning);
        var cleanedText = Cleaned(text);
        var joined = cleanedWarning.Length > 0 && cleanedText.Length > 0 ? cleanedWarning + LineBreak + cleanedText : cleanedWarning + cleanedText;
        return TextSanitizer.Clean(joined, MisskeyDefaults.MaxBodyChars, allowLineBreaks: true);
    }

    /// <summary>
    /// The preview label of an item without text: the file label when it has files, else null.
    /// </summary>
    /// <param name="text">The cleaned text of the item</param>
    /// <param name="hasFiles">True when the item carries at least one file</param>
    internal static string? LabelOf(string text, bool hasFiles) => text.Length == 0 && hasFiles ? NotifyPreviewLabels.File : null;

    /// <summary>
    /// True when the member is a non-empty array, a string or an object (a file reference of a note or a chat message).
    /// </summary>
    /// <param name="element">The packed item</param>
    /// <param name="name">The member name</param>
    internal static bool HasReference(JsonElement element, string name)
    {
        var child = MastodonJsonReader.Child(element, name);
        return child.ValueKind switch
        {
            JsonValueKind.Array => child.GetArrayLength() > 0,
            JsonValueKind.String => MastodonJsonReader.ReadString(element, name) is { Length: > 0 },
            JsonValueKind.Object => true,
            _ => false,
        };
    }

    /// <summary>
    /// Reads a time as UTC; an unreadable or missing one is false.
    /// </summary>
    /// <param name="raw">The time as the server wrote it</param>
    /// <param name="utc">The time, Kind Utc</param>
    internal static bool TryReadUtc(string? raw, out DateTime utc)
    {
        utc = default;
        if (raw is null
            || !DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var parsed))
        {
            return false;
        }

        utc = parsed.UtcDateTime;
        return true;
    }

    private static string Cleaned(string? raw) =>
        TextSanitizer.Clean(
            raw is { Length: > MisskeyDefaults.MaxRawChars } ? raw[..MisskeyDefaults.MaxRawChars] : raw,
            MisskeyDefaults.MaxBodyChars,
            allowLineBreaks: true).Trim();

    /// <summary>
    /// The sender of an item.
    /// </summary>
    /// <param name="Name">The cleaned display name, else the user name</param>
    /// <param name="Address">The address on the server</param>
    /// <param name="IsBot">True when the account is flagged as a bot</param>
    internal readonly record struct Sender(string Name, string Address, bool IsBot);
}
