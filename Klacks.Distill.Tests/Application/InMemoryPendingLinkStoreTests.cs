// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.LinkedDevices;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class InMemoryPendingLinkStoreTests
{
    private static readonly DateTime Now = new(2026, 11, 28, 9, 0, 0, DateTimeKind.Utc);

    [Test]
    public void One_unfinished_link_at_a_time_and_a_finished_one_does_not_block()
    {
        var store = new InMemoryPendingLinkStore();
        var first = Link();

        store.TryAdd(first).ShouldBeTrue();
        store.TryAdd(Link()).ShouldBeFalse();
        first.Finish(LinkPhase.Failed, LinkFailureReason.Cancelled, null, null, Now);
        store.TryAdd(Link()).ShouldBeTrue();
        store.All().Count.ShouldBe(2);
        store.Find(first.Id).ShouldBe(first);
        store.Remove(first.Id);
        store.Find(first.Id).ShouldBeNull();
    }

    private static PendingLink Link() =>
        new(Guid.NewGuid(), Guid.NewGuid(), HelperNetwork.WhatsApp, "WhatsApp", null, null, new byte[32], Now.AddMinutes(3));
}
