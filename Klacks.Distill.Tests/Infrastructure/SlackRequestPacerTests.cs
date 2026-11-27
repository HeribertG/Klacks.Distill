// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Slack;
using Klacks.Distill.Tests.Api;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class SlackRequestPacerTests
{
    private const int StandardSpacingMilliseconds = 1200;
    private const int SearchSpacingMilliseconds = 3500;

    private static readonly DateTimeOffset Start = new(2026, 11, 27, 8, 0, 0, TimeSpan.Zero);
    private static readonly Guid AccountA = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid AccountB = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private AdjustableTimeProvider _time = null!;
    private SlackRequestPacer _pacer = null!;

    [SetUp]
    public void SetUp()
    {
        _time = new AdjustableTimeProvider(Start);
        _pacer = new SlackRequestPacer(_time);
    }

    [Test]
    public void Calls_of_one_method_and_account_are_spaced_and_time_that_passed_counts()
    {
        _pacer.ReserveTurn(AccountA, SlackApiMethods.ConversationsHistory).ShouldBe(TimeSpan.Zero);
        _pacer.ReserveTurn(AccountA, SlackApiMethods.ConversationsHistory).ShouldBe(TimeSpan.FromMilliseconds(StandardSpacingMilliseconds));
        _pacer.ReserveTurn(AccountA, SlackApiMethods.ConversationsHistory).ShouldBe(TimeSpan.FromMilliseconds(2 * StandardSpacingMilliseconds));

        _time.Advance(TimeSpan.FromSeconds(10));

        _pacer.ReserveTurn(AccountA, SlackApiMethods.ConversationsHistory).ShouldBe(TimeSpan.Zero);
    }

    [Test]
    public void Search_is_spaced_wider_and_auth_test_not_at_all()
    {
        _pacer.ReserveTurn(AccountA, SlackApiMethods.SearchMessages);
        _pacer.ReserveTurn(AccountA, SlackApiMethods.SearchMessages).ShouldBe(TimeSpan.FromMilliseconds(SearchSpacingMilliseconds));
        _pacer.ReserveTurn(AccountA, SlackApiMethods.AuthTest).ShouldBe(TimeSpan.Zero);
        _pacer.ReserveTurn(AccountA, SlackApiMethods.AuthTest).ShouldBe(TimeSpan.Zero);
    }

    [Test]
    public void Accounts_and_methods_are_paced_separately()
    {
        _pacer.ReserveTurn(AccountA, SlackApiMethods.ConversationsHistory);

        _pacer.ReserveTurn(AccountB, SlackApiMethods.ConversationsHistory).ShouldBe(TimeSpan.Zero);
        _pacer.ReserveTurn(AccountA, SlackApiMethods.ConversationsReplies).ShouldBe(TimeSpan.Zero);
    }

    [Test]
    public async Task A_delay_of_zero_completes_at_once()
    {
        await _pacer.DelayAsync(TimeSpan.Zero, CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(1));
    }
}
