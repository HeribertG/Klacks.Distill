// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.ChannelSetup;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public sealed class ChannelSetupProgressTests
{
    private static readonly DateTime Chosen = new(2026, 12, 7, 10, 0, 0, DateTimeKind.Utc);

    [Test]
    public void A_chosen_kind_without_an_account_is_open()
    {
        var guide = Guide(ChannelSetupState.Guiding, Choice(SourceKind.Telegram));

        ChannelSetupProgress.OpenKinds(guide, []).ShouldBe([SourceKind.Telegram]);
    }

    [Test]
    public void An_account_created_at_or_after_the_choice_makes_the_kind_done()
    {
        var guide = Guide(ChannelSetupState.Guiding, Choice(SourceKind.Telegram));

        ChannelSetupProgress.OpenKinds(guide, [new SourceKindStat(SourceKind.Telegram, 1, Chosen)]).ShouldBeEmpty();
    }

    [Test]
    public void An_account_older_than_the_choice_does_not_make_it_done_so_a_second_account_can_be_guided()
    {
        var guide = Guide(ChannelSetupState.Guiding, Choice(SourceKind.Imap));

        ChannelSetupProgress.OpenKinds(guide, [new SourceKindStat(SourceKind.Imap, 1, Chosen.AddMinutes(-1))])
            .ShouldBe([SourceKind.Imap]);
    }

    [Test]
    public void A_skipped_kind_is_never_open()
    {
        var guide = Guide(ChannelSetupState.Guiding, Choice(SourceKind.Signal, skipped: true));

        ChannelSetupProgress.OpenKinds(guide, []).ShouldBeEmpty();
    }

    [Test]
    public void Open_kinds_follow_the_catalogue_order()
    {
        var guide = Guide(ChannelSetupState.Guiding, Choice(SourceKind.Discourse), Choice(SourceKind.Imap), Choice(SourceKind.Telegram));

        ChannelSetupProgress.OpenKinds(guide, []).ShouldBe([SourceKind.Imap, SourceKind.Telegram, SourceKind.Discourse]);
    }

    [TestCase(ChannelSetupState.Postponed, true)]
    [TestCase(ChannelSetupState.Guiding, true)]
    [TestCase(ChannelSetupState.Choosing, false)]
    [TestCase(ChannelSetupState.Finished, false)]
    [TestCase(ChannelSetupState.NotStarted, false)]
    public void Only_a_postponed_or_running_guide_with_open_kinds_asks_for_a_reminder(ChannelSetupState state, bool expected)
    {
        var guide = Guide(state, Choice(SourceKind.Mastodon));

        ChannelSetupProgress.NeedsReminder(guide, []).ShouldBe(expected);
        ChannelSetupProgress.NeedsReminder(Guide(state), []).ShouldBeFalse();
    }

    private static ChannelSetupGuide Guide(ChannelSetupState state, params ChannelSetupChoice[] choices) =>
        new() { State = state, Choices = choices };

    private static ChannelSetupChoice Choice(SourceKind kind, bool skipped = false) =>
        new() { Kind = kind, Skipped = skipped, ChosenUtc = Chosen };
}
