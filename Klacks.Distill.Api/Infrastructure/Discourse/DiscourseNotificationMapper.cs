// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mastodon;

namespace Klacks.Distill.Api.Infrastructure.Discourse;

/// <summary>
/// The trust boundary for the Discourse answers; it never throws. A notification is kept only when its type is addressed to the
/// owner (<see cref="DiscourseNotificationTypes.KindOf"/>); any other type is noise (skipped, not counted). An addressed notification
/// without a valid id, numeric type, readable time (read as UTC), a <c>data.original_post_id</c> that is a <see cref="DiscourseId"/>
/// or a non-empty <c>data.original_username</c> is malformed: dropped and counted. The author name is cleaned and capped at
/// <see cref="DiscourseDefaults.MaxSenderNameChars"/>, the topic title at <see cref="DiscourseDefaults.MaxTitleChars"/> (a missing
/// title stays empty). <c>display_username</c> is never read (Discourse may put "3 replies" there). A post gives its id, its author
/// and its <c>raw</c> text cut at <see cref="DiscourseDefaults.MaxRawChars"/>; a post with <c>deleted_at</c> set is gone. The own
/// user needs <c>current_user.id</c> as a positive JSON number and a non-empty <c>current_user.username</c>.
/// </summary>
internal static class DiscourseNotificationMapper
{
    /// <summary>
    /// Maps the notification list answer; null when it is not an object with a <c>notifications</c> array.
    /// </summary>
    /// <param name="root">The answer of <c>notifications.json</c></param>
    internal static DiscourseNotificationPage? MapPage(JsonElement root)
    {
        var list = MastodonJsonReader.Child(root, DiscourseApiConstants.NotificationsProperty);
        if (list.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var items = new List<DiscourseNotification>();
        var seen = new List<string>();
        var dropped = 0;
        var count = 0;
        foreach (var element in list.EnumerateArray())
        {
            count++;
            if (ReadId(element, DiscourseApiConstants.IdProperty) is { } id)
            {
                seen.Add(id);
            }

            if (Map(element, out var wasDropped) is { } item)
            {
                items.Add(item);
            }

            if (wasDropped)
            {
                dropped++;
            }
        }

        return new DiscourseNotificationPage(items, seen, dropped, count == DiscourseDefaults.PageSize);
    }

    /// <summary>
    /// Maps one element of the list.
    /// </summary>
    /// <param name="element">One element of the notification list</param>
    /// <param name="dropped">True when the item was malformed and is counted as dropped</param>
    /// <returns>The addressed notification, or null for noise and for a malformed item</returns>
    internal static DiscourseNotification? Map(JsonElement element, out bool dropped)
    {
        dropped = true;
        var type = MastodonJsonReader.Child(element, DiscourseApiConstants.NotificationTypeProperty);
        if (ReadId(element, DiscourseApiConstants.IdProperty) is not { } id
            || type.ValueKind != JsonValueKind.Number
            || !type.TryGetInt32(out var typeNumber))
        {
            return null;
        }

        if (DiscourseNotificationTypes.KindOf(typeNumber) is not { } kind)
        {
            dropped = false;
            return null;
        }

        var data = MastodonJsonReader.Child(element, DiscourseApiConstants.DataProperty);
        var author = TextSanitizer.CleanName(
            MastodonJsonReader.ReadString(data, DiscourseApiConstants.OriginalUserNameProperty), DiscourseDefaults.MaxSenderNameChars);
        if (ReadId(data, DiscourseApiConstants.OriginalPostIdProperty) is not { } postId
            || author.Length == 0
            || !TryReadUtc(MastodonJsonReader.ReadString(element, DiscourseApiConstants.CreatedAtProperty), out var createdUtc))
        {
            return null;
        }

        dropped = false;
        var title = TextSanitizer.CleanName(
            MastodonJsonReader.ReadString(data, DiscourseApiConstants.TopicTitleProperty), DiscourseDefaults.MaxTitleChars);
        return new DiscourseNotification(id, postId, kind, title, author, createdUtc);
    }

    /// <summary>
    /// Maps the answer of <c>posts/{id}.json</c>.
    /// </summary>
    /// <param name="root">The answer</param>
    /// <param name="gone">True when the forum marks the post as deleted</param>
    /// <returns>The post, or null when it is gone or malformed</returns>
    internal static DiscoursePost? MapPost(JsonElement root, out bool gone)
    {
        gone = false;
        if (ReadId(root, DiscourseApiConstants.IdProperty) is not { } id)
        {
            return null;
        }

        var deletedAt = MastodonJsonReader.Child(root, DiscourseApiConstants.DeletedAtProperty);
        if (deletedAt.ValueKind is not (JsonValueKind.Undefined or JsonValueKind.Null))
        {
            gone = true;
            return null;
        }

        var raw = MastodonJsonReader.ReadString(root, DiscourseApiConstants.RawProperty) ?? string.Empty;
        return new DiscoursePost(
            id,
            TextSanitizer.CleanName(MastodonJsonReader.ReadString(root, DiscourseApiConstants.UserNameProperty), DiscourseDefaults.MaxSenderNameChars),
            raw.Length > DiscourseDefaults.MaxRawChars ? raw[..DiscourseDefaults.MaxRawChars] : raw);
    }

    /// <summary>
    /// Maps the answer of <c>session/current.json</c>; null unless it names a positive numeric id and a user name.
    /// </summary>
    /// <param name="root">The answer</param>
    internal static DiscourseIdentity? MapIdentity(JsonElement root)
    {
        var user = MastodonJsonReader.Child(root, DiscourseApiConstants.CurrentUserProperty);
        var name = TextSanitizer.CleanName(MastodonJsonReader.ReadString(user, DiscourseApiConstants.UserNameProperty), FieldLimits.NameLength);
        return ReadId(user, DiscourseApiConstants.IdProperty) is { } id && name.Length > 0 ? new DiscourseIdentity(id, name) : null;
    }

    private static string? ReadId(JsonElement element, string name)
    {
        var value = MastodonJsonReader.Child(element, name);
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt64(out var number))
        {
            return null;
        }

        var text = number.ToString(CultureInfo.InvariantCulture);
        return DiscourseId.IsId(text) ? text : null;
    }

    private static bool TryReadUtc(string? raw, out DateTime utc)
    {
        utc = default;
        if (raw is null || !DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed))
        {
            return false;
        }

        utc = parsed.UtcDateTime;
        return true;
    }
}
