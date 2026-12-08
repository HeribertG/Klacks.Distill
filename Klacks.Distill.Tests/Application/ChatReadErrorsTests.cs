// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The one rule on whether a chat source still answers after a read (and may be asked again in the re-read of the same pass): only no
/// error and the warnings that leave the source usable say yes; every stop of the Slack or the Telegram reader, and any value the rule
/// does not know, says no. Every error value an account can carry is classified here, so a new value cannot be missed.
/// </summary>
[TestFixture]
public class ChatReadErrorsTests
{
    private static readonly Dictionary<string, bool> Classified = new(StringComparer.Ordinal)
    {
        [SourceAccountErrors.SignInRequired] = false,
        [SourceAccountErrors.SignInNotConfigured] = false,
        [SourceAccountErrors.SignInServiceUnreachable] = false,
        [SourceAccountErrors.SignInAppRejected] = false,
        [SourceAccountErrors.SlackRateLimited] = false,
        [SourceAccountErrors.SlackMissingScope] = true,
        [SourceAccountErrors.SlackSearchUnavailable] = true,
        [SourceAccountErrors.SlackUnavailable] = false,
        [SourceAccountErrors.TelegramFloodWait] = false,
        [SourceAccountErrors.TelegramUnreachable] = false,
        [SourceAccountErrors.TelegramTimeLimit] = false,
        [SourceAccountErrors.TelegramMethodRefused] = false,
        [SourceAccountErrors.TelegramListIncomplete] = true,
        [SourceAccountErrors.MastodonRateLimited] = false,
        [SourceAccountErrors.MastodonUnavailable] = false,
        [SourceAccountErrors.MastodonTimeLimit] = false,
        [SourceAccountErrors.MastodonItemTooLarge] = false,
        [SourceAccountErrors.HackerNewsUnavailable] = false,
        [SourceAccountErrors.HackerNewsTimeLimit] = false,
        [SourceAccountErrors.HackerNewsUserGone] = false,
        [SourceAccountErrors.DiscourseUnavailable] = false,
        [SourceAccountErrors.DiscourseRateLimited] = false,
        [SourceAccountErrors.DiscourseTimeLimit] = false,
        [SourceAccountErrors.MisskeyUnavailable] = false,
        [SourceAccountErrors.MisskeyRateLimited] = false,
        [SourceAccountErrors.MisskeyTimeLimit] = false,
        [SourceAccountErrors.UnsupportedSourceKind] = false,
        [SourceAccountErrors.MailSkippedAfterFailedPasses] = false,
        [SourceAccountErrors.HelperMissing] = false,
        [SourceAccountErrors.HelperRejected] = false,
        [SourceAccountErrors.HelperCrashing] = false,
        [SourceAccountErrors.HelperOutdated] = false,
        [SourceAccountErrors.NetworkTemporaryBan] = false,
        [SourceAccountErrors.DeviceKeysInUse] = false,
        [SourceAccountErrors.PrimaryDeviceIdle] = false,
        [SourceAccountErrors.NetworkUnreachable] = false,
    };

    [Test]
    public void Every_error_value_is_classified()
    {
        var values = typeof(SourceAccountErrors).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.IsLiteral)
            .Select(field => (string)field.GetRawConstantValue()!)
            .ToList();

        values.ShouldBe(Classified.Keys, ignoreOrder: true);
    }

    [Test]
    public void No_error_leaves_the_source_usable() => ChatReadErrors.LeavesSourceUsable(null).ShouldBeTrue();

    [TestCaseSource(nameof(Values))]
    public void Each_error_value_is_decided_by_the_one_rule(string value) =>
        ChatReadErrors.LeavesSourceUsable(value).ShouldBe(Classified[value]);

    [TestCase(SourceKind.Slack, SourceAccountErrors.SlackRateLimited)]
    [TestCase(SourceKind.Telegram, SourceAccountErrors.TelegramTimeLimit)]
    [TestCase(SourceKind.Mastodon, SourceAccountErrors.MastodonTimeLimit)]
    [TestCase(SourceKind.Imap, SourceAccountErrors.UnsupportedSourceKind)]
    [TestCase(SourceKind.WhatsApp, SourceAccountErrors.UnsupportedSourceKind)]
    [TestCase((SourceKind)99, SourceAccountErrors.UnsupportedSourceKind)]
    public void The_time_limit_error_follows_the_kind(SourceKind kind, string expected) =>
        ChatReadErrors.TimeLimitFor(kind).ShouldBe(expected);

    [TestCase(SourceAccountErrors.MastodonRateLimited)]
    [TestCase(SourceAccountErrors.MastodonUnavailable)]
    [TestCase(SourceAccountErrors.MastodonTimeLimit)]
    [TestCase(SourceAccountErrors.MastodonItemTooLarge)]
    public void No_mastodon_error_leaves_the_source_usable(string error) =>
        ChatReadErrors.LeavesSourceUsable(error).ShouldBeFalse();

    [Test]
    public void The_time_limit_of_hacker_news_is_its_own() =>
        ChatReadErrors.TimeLimitFor(SourceKind.HackerNews).ShouldBe(SourceAccountErrors.HackerNewsTimeLimit);

    [TestCase(SourceAccountErrors.HackerNewsUnavailable)]
    [TestCase(SourceAccountErrors.HackerNewsTimeLimit)]
    [TestCase(SourceAccountErrors.HackerNewsUserGone)]
    public void No_hacker_news_error_leaves_the_source_usable(string error) =>
        ChatReadErrors.LeavesSourceUsable(error).ShouldBeFalse();

    [Test]
    public void The_time_limit_of_discourse_is_its_own() =>
        ChatReadErrors.TimeLimitFor(SourceKind.Discourse).ShouldBe(SourceAccountErrors.DiscourseTimeLimit);

    [TestCase(SourceAccountErrors.DiscourseUnavailable)]
    [TestCase(SourceAccountErrors.DiscourseRateLimited)]
    [TestCase(SourceAccountErrors.DiscourseTimeLimit)]
    public void No_discourse_error_leaves_the_source_usable(string error) =>
        ChatReadErrors.LeavesSourceUsable(error).ShouldBeFalse();

    [Test]
    public void The_time_limit_of_misskey_is_its_own() =>
        ChatReadErrors.TimeLimitFor(SourceKind.Misskey).ShouldBe(SourceAccountErrors.MisskeyTimeLimit);

    [TestCase(SourceAccountErrors.MisskeyUnavailable)]
    [TestCase(SourceAccountErrors.MisskeyRateLimited)]
    [TestCase(SourceAccountErrors.MisskeyTimeLimit)]
    public void No_misskey_error_leaves_the_source_usable(string error) =>
        ChatReadErrors.LeavesSourceUsable(error).ShouldBeFalse();

    [Test]
    public void An_unknown_value_does_not_leave_the_source_usable() =>
        ChatReadErrors.LeavesSourceUsable("SomethingNew").ShouldBeFalse();

    private static IEnumerable<string> Values() => Classified.Keys;
}
