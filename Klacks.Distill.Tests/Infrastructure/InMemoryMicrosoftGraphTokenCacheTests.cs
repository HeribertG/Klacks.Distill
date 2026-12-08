// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Identity;
using Klacks.Distill.Tests.Api;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class InMemoryMicrosoftGraphTokenCacheTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 27, 8, 0, 0, TimeSpan.Zero);

    [Test]
    public void A_graph_token_is_never_seen_by_the_mailbox_cache_and_the_other_way_round()
    {
        var time = new AdjustableTimeProvider(Now);
        var graph = new InMemoryMicrosoftGraphTokenCache(time);
        var mailbox = new InMemoryMicrosoftAccessTokenCache(time);
        var accountId = Guid.NewGuid();

        graph.Store(accountId, "graph-token", 3600, "source-secret");
        mailbox.Store(accountId, "imap-token", 3600);

        var cached = graph.TryGet(accountId).ShouldNotBeNull();
        cached.AccessToken.ShouldBe("graph-token");
        cached.UsedProtectedSecret.ShouldBe("source-secret");
        mailbox.TryGet(accountId).ShouldBe("imap-token");
        graph.Forget(accountId);
        graph.TryGet(accountId).ShouldBeNull();
        mailbox.TryGet(accountId).ShouldBe("imap-token");
    }

    [Test]
    public void Clear_drops_the_graph_tokens_of_all_accounts()
    {
        var graph = new InMemoryMicrosoftGraphTokenCache(new AdjustableTimeProvider(Now));
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        graph.Store(first, "graph-token", 3600, "source-secret");
        graph.Store(second, "other-graph-token", 3600, "other-secret");

        graph.Clear();

        graph.TryGet(first).ShouldBeNull();
        graph.TryGet(second).ShouldBeNull();
    }

    [Test]
    public void A_graph_token_inside_the_safety_margin_is_not_given_out()
    {
        var time = new AdjustableTimeProvider(Now);
        var graph = new InMemoryMicrosoftGraphTokenCache(time);
        var accountId = Guid.NewGuid();

        graph.Store(accountId, "graph-token", 600, "source-secret");
        time.Advance(TimeSpan.FromMinutes(6));

        graph.TryGet(accountId).ShouldBeNull();
    }
}
