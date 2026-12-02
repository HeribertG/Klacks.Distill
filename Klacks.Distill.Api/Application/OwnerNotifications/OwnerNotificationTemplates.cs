// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.OwnerNotifications;

/// <summary>
/// The only place that builds a notification message. A message is the fixed header, one fixed line per kind that has a count (in
/// the order sign-in lost, fetch failing, budget used up, deadline soon), and one closing line: the link into Distill when a valid
/// link base is set, else a fixed "details are in Distill". Counts are numbers; the link is the owner's own validated address; nothing
/// else flows into the text. An unknown language falls back to German.
/// </summary>
public static class OwnerNotificationTemplates
{
    /// <param name="dueCounts">How many due situations each kind has; a kind without a positive count gets no line</param>
    /// <param name="language">One of the four template languages</param>
    /// <param name="linkBaseUrl">The owner's saved link base, or null</param>
    public static OwnerNotificationText Render(IReadOnlyDictionary<OwnerNotificationKind, int> dueCounts, string language, string? linkBaseUrl)
    {
        var set = SetFor(language);
        var lines = new List<string> { set.Header };
        AddLine(lines, dueCounts, OwnerNotificationKind.SignInLost, set.SignInLost);
        AddLine(lines, dueCounts, OwnerNotificationKind.FetchFailing, set.FetchFailing);
        AddLine(lines, dueCounts, OwnerNotificationKind.BudgetUsedUp, set.BudgetUsedUp);
        AddLine(lines, dueCounts, OwnerNotificationKind.DeadlineSoon, set.DeadlineSoon);
        lines.Add(LinkLine(set, linkBaseUrl) ?? set.NoLink);
        return Text(lines);
    }

    /// <param name="language">One of the four template languages</param>
    /// <param name="linkBaseUrl">The owner's saved link base, or null</param>
    public static OwnerNotificationText RenderTest(string language, string? linkBaseUrl)
    {
        var set = SetFor(language);
        var lines = new List<string> { set.Test };
        if (LinkLine(set, linkBaseUrl) is { } link)
        {
            lines.Add(link);
        }

        return Text(lines);
    }

    private static OwnerNotificationTemplateSet SetFor(string language) =>
        OwnerNotificationTemplateTexts.ByLanguage.TryGetValue(language ?? string.Empty, out var set)
            ? set
            : OwnerNotificationTemplateTexts.ByLanguage[OwnerNotificationLanguages.Default];

    private static void AddLine(List<string> lines, IReadOnlyDictionary<OwnerNotificationKind, int> counts, OwnerNotificationKind kind, string template)
    {
        if (counts.TryGetValue(kind, out var count) && count > 0)
        {
            lines.Add(string.Format(CultureInfo.InvariantCulture, template, count));
        }
    }

    private static string? LinkLine(OwnerNotificationTemplateSet set, string? linkBaseUrl) =>
        LinkBaseUrlRule.TryNormalize(linkBaseUrl, out var normalized) && normalized is not null
            ? string.Format(CultureInfo.InvariantCulture, set.OpenLink, LinkBaseUrlRule.DashboardUrl(normalized))
            : null;

    private static OwnerNotificationText Text(List<string> lines) =>
        new OwnerNotificationText(string.Join(OwnerNotificationRules.LineSeparator, lines));
}
