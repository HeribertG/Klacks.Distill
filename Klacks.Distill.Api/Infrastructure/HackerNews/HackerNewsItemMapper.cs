// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Infrastructure.HackerNews;

/// <summary>
/// The trust boundary for the answers of the Hacker News API; it never throws. Ids are read as positive JSON integers, rendered
/// invariantly and re-checked with <see cref="HackerNewsId"/>; a creation time outside the representable range is no time; at most
/// <see cref="HackerNewsDefaults.MaxKidsPerItem"/> reply ids are kept; an author that is not a <see cref="HackerNewsUserName"/> is no
/// author; a title is decoded, cleaned and capped; the text stays raw HTML cut at <see cref="HackerNewsDefaults.MaxHtmlChars"/> until
/// <see cref="ToReply"/> turns it into plain text. <see cref="ToReply"/> is the one rule of what counts: a live comment by someone
/// other than the owner (case-sensitive) whose parent is the watched item.
/// </summary>
internal static class HackerNewsItemMapper
{
    private static readonly long MaxUnixSeconds = DateTimeOffset.MaxValue.ToUnixTimeSeconds();

    internal static HackerNewsItem? MapItem(JsonElement element)
    {
        if (IdOf(element, HackerNewsApiConstants.IdProperty) is not { } id)
        {
            return null;
        }

        var by = StringOf(element, HackerNewsApiConstants.ByProperty);
        var title = StringOf(element, HackerNewsApiConstants.TitleProperty);
        var html = StringOf(element, HackerNewsApiConstants.TextProperty);
        return new HackerNewsItem(
            id,
            StringOf(element, HackerNewsApiConstants.TypeProperty),
            HackerNewsUserName.IsUserName(by) ? by : null,
            TimeOf(element),
            html is { Length: > HackerNewsDefaults.MaxHtmlChars } ? html[..HackerNewsDefaults.MaxHtmlChars] : html,
            title is null ? null : TextSanitizer.CleanName(HackerNewsHtmlText.ToPlainText(title), HackerNewsDefaults.MaxTitleChars),
            IdOf(element, HackerNewsApiConstants.ParentProperty),
            IdsOf(element, HackerNewsApiConstants.KidsProperty).Take(HackerNewsDefaults.MaxKidsPerItem).ToList(),
            Child(element, HackerNewsApiConstants.DeletedProperty).ValueKind == JsonValueKind.True,
            Child(element, HackerNewsApiConstants.DeadProperty).ValueKind == JsonValueKind.True);
    }

    internal static HackerNewsUser? MapUser(JsonElement element)
    {
        var id = StringOf(element, HackerNewsApiConstants.IdProperty);
        return HackerNewsUserName.IsUserName(id)
            ? new HackerNewsUser(id, IdsOf(element, HackerNewsApiConstants.SubmittedProperty).ToList())
            : null;
    }

    internal static AddressedNotification? ToReply(HackerNewsItem item, HackerNewsItem parent, string ownUserName, DateTime nowUtc) =>
        item.Deleted || item.Dead
        || !string.Equals(item.Type, HackerNewsApiConstants.CommentType, StringComparison.Ordinal)
        || item.By is null
        || string.Equals(item.By, ownUserName, StringComparison.Ordinal)
        || !string.Equals(item.Parent, parent.Id, StringComparison.Ordinal)
        || item.CreatedUtc is not { } created
            ? null
            : new AddressedNotification(
                item.Id, parent.Id, NetworkNotificationKind.Reply, item.By, item.By,
                HackerNewsHtmlText.ToPlainText(item.Html), created > nowUtc ? nowUtc : created, false, null);

    private static JsonElement Child(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var child) ? child : default;

    private static string? StringOf(JsonElement element, string name)
    {
        var child = Child(element, name);
        return child.ValueKind == JsonValueKind.String ? child.GetString() : null;
    }

    private static string? IdOf(JsonElement element, string name) => IdFrom(Child(element, name));

    private static string? IdFrom(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt64(out var number) || number <= 0)
        {
            return null;
        }

        var id = number.ToString(CultureInfo.InvariantCulture);
        return HackerNewsId.IsItemId(id) ? id : null;
    }

    private static IEnumerable<string> IdsOf(JsonElement element, string name)
    {
        var list = Child(element, name);
        if (list.ValueKind != JsonValueKind.Array)
        {
            yield break;
        }

        foreach (var value in list.EnumerateArray())
        {
            if (IdFrom(value) is { } id)
            {
                yield return id;
            }
        }
    }

    private static DateTime? TimeOf(JsonElement element)
    {
        var value = Child(element, HackerNewsApiConstants.TimeProperty);
        return value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var seconds) && seconds >= 0 && seconds <= MaxUnixSeconds
            ? DateTimeOffset.FromUnixTimeSeconds(seconds).UtcDateTime
            : null;
    }
}
