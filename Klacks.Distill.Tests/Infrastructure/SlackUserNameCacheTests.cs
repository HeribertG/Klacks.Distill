// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Infrastructure.Slack;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class SlackUserNameCacheTests
{
    private static readonly DateTimeOffset Start = new(2026, 11, 27, 8, 0, 0, TimeSpan.Zero);
    private static readonly Guid Account = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid Other = Guid.Parse("33333333-3333-3333-3333-333333333333");

    [Test]
    public void An_expired_entry_is_not_returned_and_is_removed_when_read()
    {
        var time = new ManualTimeProvider(Start);
        var cache = new SlackUserNameCache(time);
        cache.Store(Account, "U0ANNA01", Person("Anna"));

        time.Advance(TimeSpan.FromHours(SlackDefaults.NameCacheHours + 1));

        cache.TryGet(Account, "U0ANNA01").ShouldBeNull();
        cache.Count.ShouldBe(0);
    }

    [Test]
    public void Forgetting_an_account_drops_only_its_names()
    {
        var cache = new SlackUserNameCache(new ManualTimeProvider(Start));
        cache.Store(Account, "U0ANNA01", Person("Anna"));
        cache.Store(Other, "U0BOBB01", Person("Bob"));

        cache.Forget(Account);

        cache.TryGet(Account, "U0ANNA01").ShouldBeNull();
        cache.TryGet(Other, "U0BOBB01").ShouldBe(Person("Bob"));
    }

    [Test]
    public void A_cached_bot_user_stays_a_bot_user()
    {
        var cache = new SlackUserNameCache(new ManualTimeProvider(Start));
        cache.Store(Account, "U0APPBOT", new SlackUserInfo("CI Bot", IsBot: true));

        cache.TryGet(Account, "U0APPBOT").ShouldBe(new SlackUserInfo("CI Bot", IsBot: true));
    }

    [Test]
    public void Beyond_its_size_the_cache_drops_the_oldest_entries_first()
    {
        var time = new ManualTimeProvider(Start);
        var cache = new SlackUserNameCache(time);
        for (var number = 0; number < SlackDefaults.MaxCachedNames + 1; number++)
        {
            cache.Store(Account, $"U{number:D7}", Person($"Name {number}"));
            time.Advance(TimeSpan.FromSeconds(1));
        }

        cache.Count.ShouldBeLessThanOrEqualTo(SlackDefaults.MaxCachedNames);
        cache.TryGet(Account, "U0000000").ShouldBeNull();
        cache.TryGet(Account, $"U{SlackDefaults.MaxCachedNames:D7}").ShouldBe(Person($"Name {SlackDefaults.MaxCachedNames}"));
    }

    [Test]
    public void Waiting_users_come_fewest_failures_first_and_leave_on_an_answer_too_many_failures_expiry_or_forget()
    {
        var time = new ManualTimeProvider(Start);
        var cache = new SlackUserNameCache(time);
        cache.HoldBack(Account, "U0FAIL01", lookupFailed: true).ShouldBe(1);
        cache.HoldBack(Account, "U0CAPP01", lookupFailed: false).ShouldBe(0);
        cache.HoldBack(Account, "U0DONE01", lookupFailed: false);
        cache.HoldBack(Other, "U0OTHR01", lookupFailed: false);
        for (var pass = 0; pass < SlackDefaults.MaxBotCheckFailures; pass++)
        {
            cache.HoldBack(Account, "U0GONE01", lookupFailed: true);
        }

        cache.Store(Account, "U0DONE01", Person("Done"));

        cache.WaitingUsers(Account).ShouldBe(["U0CAPP01", "U0FAIL01"]);
        cache.Forget(Other);
        cache.WaitingUsers(Other).ShouldBeEmpty();
        time.Advance(TimeSpan.FromHours(SlackDefaults.NameCacheHours + 1));
        cache.WaitingUsers(Account).ShouldBeEmpty();
    }

    private static SlackUserInfo Person(string name) => new(name, IsBot: false);
}
