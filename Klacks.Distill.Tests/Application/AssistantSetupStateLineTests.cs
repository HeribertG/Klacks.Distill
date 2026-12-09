// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Setup;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The setup line the assistant gets in its volatile prompt: present only while no channel is connected or the channel guide still has
/// open kinds; it states the guide's state in words and tells the model to lead a "how do I go on" to open_channel_setup. It is built
/// from states, kinds and counts only.
/// </summary>
[TestFixture]
public class AssistantSetupStateLineTests
{
    private static readonly DateTime Chosen = new(2026, 12, 9, 9, 0, 0, DateTimeKind.Utc);

    [Test]
    public void A_fresh_installation_whose_guide_was_postponed_names_no_channel_the_postponed_guide_and_the_next_step()
    {
        var guide = Guide(ChannelSetupState.Postponed, autoOpened: true);

        var line = AssistantSetupStateLine.Compose(guide, [], null).ShouldNotBeNull();

        line.ShouldContain("AI model: ready");
        line.ShouldContain("connected channels: none");
        line.ShouldContain("postponed");
        line.ShouldContain("opens by itself once more at the next start");
        line.ShouldContain(AssistantSkillNames.OpenChannelSetup);
        line.ShouldContain("\"weiter\"");
    }

    [TestCase(ChannelSetupState.NotStarted, "never opened")]
    [TestCase(ChannelSetupState.Choosing, "opened, no channel chosen yet")]
    [TestCase(ChannelSetupState.Finished, "finished")]
    public void Every_state_of_the_guide_is_named(ChannelSetupState state, string words)
    {
        AssistantSetupStateLine.Compose(Guide(state, autoOpened: false), [], null).ShouldNotBeNull().ShouldContain(words);
    }

    [Test]
    public void A_guide_that_already_came_back_does_not_promise_another_comeback()
    {
        var guide = Guide(ChannelSetupState.Postponed, autoOpened: true);
        guide.AutoReopenedUtc = Chosen;

        AssistantSetupStateLine.Compose(guide, [], null).ShouldNotBeNull().ShouldNotContain("once more");
    }

    [Test]
    public void A_postponed_guide_of_an_installation_with_a_channel_promises_no_comeback()
    {
        var guide = Guide(ChannelSetupState.Postponed, autoOpened: true, new ChannelSetupChoice { Kind = SourceKind.Telegram, ChosenUtc = Chosen });
        SourceKindStat[] stats = [new(SourceKind.Imap, 1, Chosen.AddMinutes(1))];

        var line = AssistantSetupStateLine.Compose(guide, stats, null).ShouldNotBeNull();

        line.ShouldContain("open in the guide: Telegram");
        line.ShouldNotContain("once more");
    }

    [Test]
    public void Open_and_skipped_kinds_are_named_while_the_guide_still_has_open_kinds()
    {
        var guide = Guide(ChannelSetupState.Guiding, autoOpened: true,
            new ChannelSetupChoice { Kind = SourceKind.Imap, ChosenUtc = Chosen },
            new ChannelSetupChoice { Kind = SourceKind.Telegram, ChosenUtc = Chosen },
            new ChannelSetupChoice { Kind = SourceKind.Signal, ChosenUtc = Chosen, Skipped = true });
        SourceKindStat[] stats = [new(SourceKind.Imap, 1, Chosen.AddMinutes(5))];

        var line = AssistantSetupStateLine.Compose(guide, stats, null).ShouldNotBeNull();

        line.ShouldContain("connected channels: Imap (1)");
        line.ShouldContain("open in the guide: Telegram");
        line.ShouldContain("skipped: Signal");
        line.ShouldContain(AssistantSkillNames.OpenChannelSetup);
    }

    [Test]
    public void A_connected_installation_without_open_kinds_gets_no_line()
    {
        var guide = Guide(ChannelSetupState.Finished, autoOpened: true, new ChannelSetupChoice { Kind = SourceKind.Telegram, ChosenUtc = Chosen });
        SourceKindStat[] stats = [new(SourceKind.Telegram, 1, Chosen.AddMinutes(1))];

        AssistantSetupStateLine.Compose(guide, stats, null).ShouldBeNull();
    }

    private static ChannelSetupGuide Guide(ChannelSetupState state, bool autoOpened, params ChannelSetupChoice[] choices) => new()
    {
        State = state,
        AutoOpenedUtc = autoOpened ? Chosen : null,
        Choices = choices,
    };
}
