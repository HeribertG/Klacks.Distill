// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Application.Assistant.Skills;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;
using NSubstitute;
using Shouldly;
using static Klacks.Distill.Tests.Application.AssistantSkillTestSupport;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The list_accounts skill lists the accounts with their display name, kind, switches, last sync, a last error that is a plain code,
/// and the effective mode; never the host, the user name or any secret of an account.
/// </summary>
[TestFixture]
public class ListAccountsSkillTests
{
    private const string HostMarker = "mail.host-marker.example";
    private const string UserMarker = "user-marker";
    private const string ErrorTextMarker = "Connection refused by 10.0.0.1: password rejected";

    private static readonly DateTime Synced = new(2026, 12, 1, 7, 0, 0, DateTimeKind.Utc);

    private IRequestHandler<ListSourceAccountsQuery, List<SourceAccountSummary>> _accounts = null!;

    [SetUp]
    public void SetUp() => _accounts = Substitute.For<IRequestHandler<ListSourceAccountsQuery, List<SourceAccountSummary>>>();

    [Test]
    public async Task The_accounts_are_listed_without_host_and_user_name()
    {
        var id = Guid.NewGuid();
        _accounts.Handle(Arg.Any<ListSourceAccountsQuery>(), Arg.Any<CancellationToken>()).Returns(
            [Summary(id, "Work", SourceKind.Slack, SourceProcessingMode.NotifyOnly, SourceAccountErrors.SlackRateLimited)]);

        var result = await new ListAccountsSkill(_accounts).ExecuteAsync(Call(), CancellationToken.None);

        result.Success.ShouldBeTrue();
        result.ContainsExternalContent.ShouldBeTrue();
        var list = result.Data.ShouldBeOfType<AssistantListResult<AssistantAccountItem>>();
        list.Items.Single().ShouldBe(new AssistantAccountItem(
            id, "Work", SourceKind.Slack, true, Synced, SourceAccountErrors.SlackRateLimited, false, SourceProcessingMode.NotifyOnly));
        Json(result).ShouldNotContain(HostMarker);
        Json(result).ShouldNotContain(UserMarker);
        MemberNames(result).Intersect(ForbiddenMemberNames).ShouldBeEmpty();
        MemberNames(result).ShouldBe(
            ["Count", "Total", "Truncated", "Items", "Id", "DisplayName", "Kind", "IsEnabled", "LastSyncUtc", "LastError", "NeedsSignIn", "EffectiveMode"],
            ignoreOrder: true);
    }

    [Test]
    public async Task A_last_error_that_is_not_a_plain_code_is_reported_as_other_and_never_as_text()
    {
        _accounts.Handle(Arg.Any<ListSourceAccountsQuery>(), Arg.Any<CancellationToken>()).Returns(
            [Summary(Guid.NewGuid(), "Mailbox", SourceKind.Imap, SourceProcessingMode.Distill, ErrorTextMarker)]);

        var result = await new ListAccountsSkill(_accounts).ExecuteAsync(Call(), CancellationToken.None);

        Json(result).ShouldNotContain("10.0.0.1");
        Json(result).ShouldNotContain("password rejected");
        result.Data.ShouldBeOfType<AssistantListResult<AssistantAccountItem>>().Items.Single().LastError.ShouldBe("Other");
    }

    [Test]
    public async Task An_account_without_error_has_no_error_code()
    {
        _accounts.Handle(Arg.Any<ListSourceAccountsQuery>(), Arg.Any<CancellationToken>()).Returns(
            [Summary(Guid.NewGuid(), "Mailbox", SourceKind.Imap, SourceProcessingMode.Distill, null)]);

        var result = await new ListAccountsSkill(_accounts).ExecuteAsync(Call(), CancellationToken.None);

        result.Data.ShouldBeOfType<AssistantListResult<AssistantAccountItem>>().Items.Single().LastError.ShouldBeNull();
    }

    [Test]
    public void It_is_read_only_and_takes_no_parameter()
    {
        var skill = new ListAccountsSkill(_accounts);

        skill.IsReadOnly.ShouldBeTrue();
        skill.Name.ShouldBe("list_accounts");
        skill.Parameters.ShouldBeEmpty();
    }

    [Test]
    public void The_skill_text_names_hacker_news()
    {
        new ListAccountsSkill(_accounts).Description.ShouldContain("Hacker News");
    }

    [Test]
    public async Task A_hacker_news_account_is_listed_without_user_name()
    {
        var id = Guid.NewGuid();
        _accounts.Handle(Arg.Any<ListSourceAccountsQuery>(), Arg.Any<CancellationToken>()).Returns(
        [
            new SourceAccountSummary(
                id, "HN", string.Empty, UserMarker, string.Empty, true, Synced, SourceAccountErrors.HackerNewsUnavailable,
                SourceAuthKind.PublicProfile, false, SourceKind.HackerNews, SourceProcessingMode.Distill, true, true, true, null),
        ]);

        var result = await new ListAccountsSkill(_accounts).ExecuteAsync(Call(), CancellationToken.None);

        result.Data.ShouldBeOfType<AssistantListResult<AssistantAccountItem>>().Items.Single().ShouldBe(new AssistantAccountItem(
            id, "HN", SourceKind.HackerNews, true, Synced, SourceAccountErrors.HackerNewsUnavailable, false, SourceProcessingMode.Distill));
        Json(result).ShouldNotContain(UserMarker);
    }

    [Test]
    public void The_skill_text_names_discourse()
    {
        new ListAccountsSkill(_accounts).Description.ShouldContain("Discourse forums");
    }

    [Test]
    public async Task A_discourse_account_is_listed_without_user_name_or_host_detail()
    {
        var id = Guid.NewGuid();
        _accounts.Handle(Arg.Any<ListSourceAccountsQuery>(), Arg.Any<CancellationToken>()).Returns(
        [
            new SourceAccountSummary(
                id, "Forum", "forum.marker.example", UserMarker, string.Empty, true, Synced, SourceAccountErrors.DiscourseUnavailable,
                SourceAuthKind.DiscourseUserApiKey, false, SourceKind.Discourse, SourceProcessingMode.Distill, true, true, true, null),
        ]);

        var result = await new ListAccountsSkill(_accounts).ExecuteAsync(Call(), CancellationToken.None);

        result.Data.ShouldBeOfType<AssistantListResult<AssistantAccountItem>>().Items.Single().ShouldBe(new AssistantAccountItem(
            id, "Forum", SourceKind.Discourse, true, Synced, SourceAccountErrors.DiscourseUnavailable, false, SourceProcessingMode.Distill));
        Json(result).ShouldNotContain(UserMarker);
        Json(result).ShouldNotContain("forum.marker.example");
    }

    [Test]
    public void The_skill_text_names_misskey()
    {
        new ListAccountsSkill(_accounts).Description.ShouldContain("Misskey accounts");
    }

    [Test]
    public async Task A_misskey_account_is_listed_without_user_name_or_host_detail()
    {
        var id = Guid.NewGuid();
        _accounts.Handle(Arg.Any<ListSourceAccountsQuery>(), Arg.Any<CancellationToken>()).Returns(
        [
            new SourceAccountSummary(
                id, "Misskey", "misskey.marker.example", UserMarker, string.Empty, true, Synced, SourceAccountErrors.MisskeyUnavailable,
                SourceAuthKind.MisskeyToken, false, SourceKind.Misskey, SourceProcessingMode.Distill, true, true, true, null),
        ]);

        var result = await new ListAccountsSkill(_accounts).ExecuteAsync(Call(), CancellationToken.None);

        result.Data.ShouldBeOfType<AssistantListResult<AssistantAccountItem>>().Items.Single().ShouldBe(new AssistantAccountItem(
            id, "Misskey", SourceKind.Misskey, true, Synced, SourceAccountErrors.MisskeyUnavailable, false, SourceProcessingMode.Distill));
        Json(result).ShouldNotContain(UserMarker);
        Json(result).ShouldNotContain("misskey.marker.example");
    }

    private static SourceAccountSummary Summary(Guid id, string name, SourceKind kind, SourceProcessingMode mode, string? error) => new(
        id, name, HostMarker, UserMarker, "INBOX", true, Synced, error, SourceAuthKind.Password, false, kind, mode, true, true, true, null);
}
