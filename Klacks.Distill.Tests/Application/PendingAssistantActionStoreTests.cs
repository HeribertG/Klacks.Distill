// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Actions;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models.Assistant;
using Klacks.Distill.Tests.Infrastructure;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The store of the open proposal: one at a time, a new one replaces it, an expired one is gone, taking is atomic, and the string
/// form names kind and count only.
/// </summary>
[TestFixture]
public class PendingAssistantActionStoreTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 3, 8, 0, 0, TimeSpan.Zero);

    private ManualTimeProvider _time = null!;
    private PendingAssistantActionStore _store = null!;

    [SetUp]
    public void SetUp()
    {
        _time = new ManualTimeProvider(Start);
        _store = new PendingAssistantActionStore(_time);
    }

    [Test]
    public void Only_one_action_is_open_and_a_new_one_replaces_it()
    {
        var first = Action();
        var second = Action();

        _store.Open(first).ShouldBeNull();
        _store.Open(second).ShouldBe(first.Id);

        _store.Current().ShouldBe(second);
        _store.TryTake(first.Id).ShouldBeNull();
        _store.TryTake(second.Id).ShouldBe(second);
        _store.Current().ShouldBeNull();
    }

    [Test]
    public void An_expired_action_cannot_be_taken()
    {
        var action = Action();
        _store.Open(action);

        _time.Advance(TimeSpan.FromMinutes(AssistantActionDefaults.PendingExpiryMinutes));

        _store.Current().ShouldBeNull();
        _store.TryTake(action.Id).ShouldBeNull();
        _store.Cancel().ShouldBeNull();
    }

    [Test]
    public void Cancel_drops_the_open_action_only_when_the_id_fits()
    {
        var action = Action();
        _store.Open(action);

        _store.Cancel(Guid.NewGuid()).ShouldBeFalse();
        _store.Current().ShouldBe(action);
        _store.Cancel(action.Id).ShouldBeTrue();
        _store.Current().ShouldBeNull();
    }

    [Test]
    public async Task Take_is_atomic_under_concurrency()
    {
        for (var attempt = 0; attempt < 200; attempt++)
        {
            var action = Action();
            _store.Open(action);
            using var start = new ManualResetEventSlim();
            var takers = Enumerable.Range(0, 4)
                .Select(_ => Task.Run(() =>
                {
                    start.Wait();
                    return _store.TryTake(action.Id);
                }))
                .ToArray();
            start.Set();
            var taken = await Task.WhenAll(takers);

            taken.Count(result => result is not null).ShouldBe(1);
        }
    }

    [Test]
    public void The_string_form_shows_kind_and_count_only()
    {
        var action = new PendingAssistantAction(
            Guid.NewGuid(), AssistantActionKind.NoteLanguage, [Guid.NewGuid()], "secret-value", "before-value", Start.UtcDateTime);

        var text = action.ToString();

        text.ShouldContain(nameof(AssistantActionKind.NoteLanguage));
        text.ShouldContain("count = 1");
        text.ShouldNotContain("secret-value");
        text.ShouldNotContain("before-value");
        text.ShouldNotContain(action.Id.ToString());
    }

    private static PendingAssistantAction Action() =>
        new(Guid.NewGuid(), AssistantActionKind.DailyTokenLimit, [], "5000", "10000",
            Start.UtcDateTime.AddMinutes(AssistantActionDefaults.PendingExpiryMinutes));
}
