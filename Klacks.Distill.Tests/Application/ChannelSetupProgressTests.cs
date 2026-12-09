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

        ChannelSetupProgress.OpenKinds(guide, [], null).ShouldBe([SourceKind.Telegram]);
    }

    [Test]
    public void An_account_created_at_or_after_the_choice_makes_the_kind_done()
    {
        var guide = Guide(ChannelSetupState.Guiding, Choice(SourceKind.Telegram));

        ChannelSetupProgress.OpenKinds(guide, [new SourceKindStat(SourceKind.Telegram, 1, Chosen)], null).ShouldBeEmpty();
    }

    [Test]
    public void An_account_older_than_the_choice_does_not_make_it_done_so_a_second_account_can_be_guided()
    {
        var guide = Guide(ChannelSetupState.Guiding, Choice(SourceKind.Imap));

        ChannelSetupProgress.OpenKinds(guide, [new SourceKindStat(SourceKind.Imap, 1, Chosen.AddMinutes(-1))], null)
            .ShouldBe([SourceKind.Imap]);
    }

    [Test]
    public void A_skipped_kind_is_never_open()
    {
        var guide = Guide(ChannelSetupState.Guiding, Choice(SourceKind.Signal, skipped: true));

        ChannelSetupProgress.OpenKinds(guide, [], null).ShouldBeEmpty();
    }

    [Test]
    public void Open_kinds_follow_the_catalogue_order()
    {
        var guide = Guide(ChannelSetupState.Guiding, Choice(SourceKind.Discourse), Choice(SourceKind.Imap), Choice(SourceKind.Telegram));

        ChannelSetupProgress.OpenKinds(guide, [], null).ShouldBe([SourceKind.Imap, SourceKind.Telegram, SourceKind.Discourse]);
    }

    [TestCase(ChannelSetupState.Postponed, true)]
    [TestCase(ChannelSetupState.Guiding, true)]
    [TestCase(ChannelSetupState.Choosing, false)]
    [TestCase(ChannelSetupState.Finished, false)]
    [TestCase(ChannelSetupState.NotStarted, false)]
    public void Only_a_postponed_or_running_guide_with_open_kinds_asks_for_a_reminder(ChannelSetupState state, bool expected)
    {
        var guide = Guide(state, Choice(SourceKind.Mastodon));

        ChannelSetupProgress.NeedsReminder(guide, [], null).ShouldBe(expected);
        ChannelSetupProgress.NeedsReminder(Guide(state), [], null).ShouldBeFalse();
    }

    [Test]
    public void A_kind_whose_playbook_run_awaits_the_check_of_a_saved_mailbox_stays_open_and_asks_for_a_reminder()
    {
        var guide = Guide(ChannelSetupState.Guiding, Choice(SourceKind.Imap), Choice(SourceKind.Telegram));
        SourceKindStat[] stats = [new(SourceKind.Imap, 1, Chosen), new(SourceKind.Telegram, 1, Chosen)];

        ChannelSetupProgress.OpenKinds(guide, stats, SourceKind.Imap).ShouldBe([SourceKind.Imap]);
        ChannelSetupProgress.IsDone(guide.Choices.First(), stats, SourceKind.Imap).ShouldBeFalse();
        ChannelSetupProgress.NeedsReminder(guide, stats, SourceKind.Imap).ShouldBeTrue();
        ChannelSetupProgress.OpenKinds(guide, stats, null).ShouldBeEmpty();
        ChannelSetupProgress.NeedsReminder(guide, stats, null).ShouldBeFalse();
    }

    [Test]
    public void A_run_that_awaits_a_check_does_not_bring_back_a_skipped_kind_or_one_that_was_not_chosen()
    {
        var guide = Guide(ChannelSetupState.Guiding, Choice(SourceKind.Imap, skipped: true));
        SourceKindStat[] stats = [new(SourceKind.Imap, 1, Chosen)];

        ChannelSetupProgress.OpenKinds(guide, stats, SourceKind.Imap).ShouldBeEmpty();
        ChannelSetupProgress.OpenKinds(Guide(ChannelSetupState.Guiding), stats, SourceKind.Imap).ShouldBeEmpty();
    }

    private static ChannelSetupGuide Guide(ChannelSetupState state, params ChannelSetupChoice[] choices) =>
        new() { State = state, Choices = choices };

    private static ChannelSetupChoice Choice(SourceKind kind, bool skipped = false) =>
        new() { Kind = kind, Skipped = skipped, ChosenUtc = Chosen };
}
