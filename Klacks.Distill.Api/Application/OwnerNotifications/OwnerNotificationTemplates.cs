// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Net;
using System.Net.Sockets;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.OwnerNotifications;

/// <summary>
/// The only place that builds a notification message. A message is the fixed header, one fixed line per kind that has a count (in
/// the order sign-in lost, fetch failing, budget used up, deadline soon), and one closing line: the link into Distill when a valid
/// link base is set, else a fixed "details are in Distill". Counts are numbers; the link is Distill's own validated address; nothing
/// else flows into the text. An unknown language falls back to German.
/// A security alert (delivery L10) is one fixed title per kind of the sign-in log, then the sign-in method (for a sign-in and the setup
/// only), the device in the closed vocabulary, the client address only when it parses as an address (printed in its canonical form,
/// without a zone, so a stored string can never reach the text as it is) and the time on the installation's wall clock, and one fixed
/// line of advice (a lock of the password way and one of the recovery-code way, which needs the right password, have their own). The summary of the events past the limit is one fixed line with their count.
/// An announced change and a reminder end with the link to the page that cancels without a sign-in (with a code of the authenticator
/// app), built from Distill's own validated address only; without such an address that line is left out.
/// </summary>
public static class OwnerNotificationTemplates
{
    /// <param name="dueCounts">How many due situations each kind has; a kind without a positive count gets no line</param>
    /// <param name="language">One of the four template languages</param>
    /// <param name="linkBaseUrl">The validated address Distill links to, or null</param>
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
    /// <param name="linkBaseUrl">The validated address Distill links to, or null</param>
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

    /// <param name="facts">The closed facts of one row of the sign-in log</param>
    /// <param name="language">One of the four template languages</param>
    /// <param name="linkBaseUrl">The validated address Distill links to, or null for no link</param>
    public static OwnerNotificationText RenderSecurity(SecurityAlertFacts facts, string language, string? linkBaseUrl = null)
    {
        var set = SecuritySetFor(language);
        if (facts.Reminder)
        {
            return RenderReminder(set, facts, linkBaseUrl);
        }

        var titles = facts.AnnouncedEffectiveLocal is null ? set.Titles : set.AnnouncedTitles;
        var title = titles.TryGetValue(facts.Kind, out var known) ? known : set.FallbackTitle;
        var details = new List<string>();
        if (ShowsMethod(facts.Kind) && facts.Method is { } method && set.Methods.TryGetValue(method, out var methodName))
        {
            details.Add(methodName);
        }

        if (Device(set, facts) is { } device)
        {
            details.Add(device);
        }

        if (CanonicalAddress(facts.Ip) is { } address)
        {
            details.Add(string.Format(CultureInfo.InvariantCulture, SecurityAlertTemplateTexts.AddressFormat, address));
        }

        details.Add(facts.LocalTime.ToString(SecurityAlertRules.TimeFormat, CultureInfo.InvariantCulture));
        var first = title + SecurityAlertTemplateTexts.TitleSeparator
            + string.Join(SecurityAlertTemplateTexts.DetailSeparator, details) + SecurityAlertTemplateTexts.SentenceEnd;
        if (facts.AnnouncedEffectiveLocal is { } effective)
        {
            var when = effective.ToString(SecurityAlertRules.EffectiveFormat, CultureInfo.InvariantCulture);
            List<string> lines = [first, string.Format(CultureInfo.InvariantCulture, set.AnnouncedEffective, when), set.AnnouncedAdvice];
            return Text(WithCancelLink(lines, set, linkBaseUrl));
        }

        return Text([first, Advice(set, facts)]);
    }

    private static OwnerNotificationText RenderReminder(SecurityAlertTemplateSet set, SecurityAlertFacts facts, string? linkBaseUrl)
    {
        var title = set.AnnouncedTitles.TryGetValue(facts.Kind, out var known) ? known : set.FallbackTitle;
        var when = (facts.AnnouncedEffectiveLocal ?? default).ToString(SecurityAlertRules.EffectiveFormat, CultureInfo.InvariantCulture);
        var effective = facts.Kind == SignInEventKind.PasskeyAdded ? set.PasskeyTrustedFrom : set.AnnouncedEffective;
        List<string> lines =
        [
            set.ReminderPrefix + title + SecurityAlertTemplateTexts.SentenceEnd,
            string.Format(CultureInfo.InvariantCulture, effective, when),
            set.ReminderAdvice,
        ];
        return Text(WithCancelLink(lines, set, linkBaseUrl));
    }

    private static List<string> WithCancelLink(List<string> lines, SecurityAlertTemplateSet set, string? linkBaseUrl)
    {
        if (LinkBaseUrlRule.TryNormalize(linkBaseUrl, out var normalized) && normalized is not null)
        {
            lines.Add(string.Format(CultureInfo.InvariantCulture, set.CancelLink, LinkBaseUrlRule.CancelChangesUrl(normalized)));
        }

        return lines;
    }

    /// <param name="count">How many security events the summary stands for</param>
    /// <param name="language">One of the four template languages</param>
    public static OwnerNotificationText RenderSecuritySummary(int count, string language) =>
        Text([string.Format(CultureInfo.InvariantCulture, SecuritySetFor(language).Summary, count)]);

    private static SecurityAlertTemplateSet SecuritySetFor(string language) =>
        SecurityAlertTemplateTexts.ByLanguage.TryGetValue(language ?? string.Empty, out var set)
            ? set
            : SecurityAlertTemplateTexts.ByLanguage[OwnerNotificationLanguages.Default];

    private static string Advice(SecurityAlertTemplateSet set, SecurityAlertFacts facts) => facts.Kind switch
    {
        SignInEventKind.SignIn when facts.Method == OwnerAuthMethod.PasswordRecoveryCode => set.RecoveryAdvice,
        SignInEventKind.RecoveryPathLocked => set.RecoveryLockAdvice,
        var kind when SecurityAlertTriggers.IsLock(kind) => set.LockAdvice,
        var kind => set.KindAdvice.TryGetValue(kind, out var advice) ? advice : set.Advice,
    };

    private static bool ShowsMethod(SignInEventKind kind) => kind is SignInEventKind.SignIn or SignInEventKind.Setup;

    private static string? Device(SecurityAlertTemplateSet set, SecurityAlertFacts facts)
    {
        var browser = SecurityAlertTemplateTexts.Browsers.TryGetValue(facts.Browser, out var browserName) ? browserName : null;
        if (SecurityAlertTemplateTexts.Platforms.TryGetValue(facts.Platform, out var platformName))
        {
            return browser is null ? platformName : platformName + SecurityAlertTemplateTexts.DeviceSeparator + browser;
        }

        if (browser is null && facts.Ip is null)
        {
            return null;
        }

        return browser is null ? set.UnknownPlatform : set.UnknownPlatform + SecurityAlertTemplateTexts.DeviceSeparator + browser;
    }

    private static string? CanonicalAddress(string? stored)
    {
        if (stored is null || !IPAddress.TryParse(stored, out var parsed))
        {
            return null;
        }

        var withoutZone = parsed.AddressFamily == AddressFamily.InterNetworkV6 ? new IPAddress(parsed.GetAddressBytes()) : parsed;
        return withoutZone.IsIPv4MappedToIPv6 ? withoutZone.MapToIPv4().ToString() : withoutZone.ToString();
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
