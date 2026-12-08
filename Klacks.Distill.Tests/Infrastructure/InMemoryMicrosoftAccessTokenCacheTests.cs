// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Identity;
using Klacks.Distill.Tests.Api;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class InMemoryMicrosoftAccessTokenCacheTests
{
    private const string AccessToken = "access-token-marker-2c3d";
    private const int LifetimeSeconds = 3600;
    private const int SafetyMarginSeconds = 300;
    private const int TestTimeoutSeconds = 10;

    private static readonly DateTimeOffset Start = new(2026, 11, 26, 8, 0, 0, TimeSpan.Zero);
    private static readonly Guid AccountA = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid AccountB = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private AdjustableTimeProvider _time = null!;
    private InMemoryMicrosoftAccessTokenCache _cache = null!;

    [SetUp]
    public void SetUp()
    {
        _time = new AdjustableTimeProvider(Start);
        _cache = new InMemoryMicrosoftAccessTokenCache(_time);
    }

    [Test]
    public void A_stored_token_is_returned_until_five_minutes_before_it_expires_and_then_dropped()
    {
        _cache.Store(AccountA, AccessToken, LifetimeSeconds);

        _cache.TryGet(AccountA).ShouldBe(AccessToken);
        _time.Advance(TimeSpan.FromSeconds(LifetimeSeconds - SafetyMarginSeconds - 1));
        _cache.TryGet(AccountA).ShouldBe(AccessToken);
        _time.Advance(TimeSpan.FromSeconds(1));
        _cache.TryGet(AccountA).ShouldBeNull();
        _cache.TokenCount.ShouldBe(0);
    }

    [Test]
    public void A_token_without_a_lifetime_or_already_inside_the_margin_is_not_kept()
    {
        _cache.Store(AccountA, AccessToken, null);
        _cache.Store(AccountB, AccessToken, SafetyMarginSeconds);

        _cache.TryGet(AccountA).ShouldBeNull();
        _cache.TryGet(AccountB).ShouldBeNull();
        _cache.TokenCount.ShouldBe(0);
    }

    [Test]
    public void Forget_drops_only_the_token_of_that_account()
    {
        _cache.Store(AccountA, AccessToken, LifetimeSeconds);
        _cache.Store(AccountB, AccessToken, LifetimeSeconds);

        _cache.Forget(AccountA);

        _cache.TryGet(AccountA).ShouldBeNull();
        _cache.TryGet(AccountB).ShouldBe(AccessToken);
    }

    [Test]
    public async Task Clear_drops_the_tokens_of_all_accounts_and_leaves_a_held_lock_alone()
    {
        _cache.Store(AccountA, AccessToken, LifetimeSeconds);
        _cache.Store(AccountB, AccessToken, LifetimeSeconds);
        var lease = await _cache.LockAsync(AccountA, CancellationToken.None);

        _cache.Clear();

        _cache.TryGet(AccountA).ShouldBeNull();
        _cache.TryGet(AccountB).ShouldBeNull();
        _cache.TokenCount.ShouldBe(0);
        _cache.LockCount.ShouldBe(1);
        lease.Dispose();
        _cache.LockCount.ShouldBe(0);
    }

    [Test]
    public async Task The_lock_of_one_account_lets_one_caller_in_at_a_time_and_is_removed_after_the_last_one()
    {
        var first = await _cache.LockAsync(AccountA, CancellationToken.None);
        var second = _cache.LockAsync(AccountA, CancellationToken.None);

        second.IsCompleted.ShouldBeFalse();
        first.Dispose();
        var secondLease = await second.WaitAsync(TimeSpan.FromSeconds(TestTimeoutSeconds));
        _cache.LockCount.ShouldBe(1);
        secondLease.Dispose();
        secondLease.Dispose();

        _cache.LockCount.ShouldBe(0);
    }

    [Test]
    public async Task Different_accounts_never_wait_for_each_other()
    {
        using var first = await _cache.LockAsync(AccountA, CancellationToken.None);

        var other = _cache.LockAsync(AccountB, CancellationToken.None);

        other.IsCompleted.ShouldBeTrue();
        (await other).Dispose();
    }

    [Test]
    public async Task A_cancelled_wait_propagates_and_leaves_no_lock_behind()
    {
        var first = await _cache.LockAsync(AccountA, CancellationToken.None);
        using var source = new CancellationTokenSource();
        var waiting = _cache.LockAsync(AccountA, source.Token);

        await source.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => waiting);
        first.Dispose();
        _cache.LockCount.ShouldBe(0);
    }
}
