// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Resources;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The one place a turn body becomes a turn request: a setup-help turn never carries a confirmation, every other turn keeps it.
/// </summary>
[TestFixture]
public class AssistantTurnInputTests
{
    private const string Language = "de";

    [Test]
    public void A_setup_help_turn_never_carries_a_confirmation()
    {
        var pending = Guid.NewGuid();

        new AssistantTurnInput("m", pending, Language, SetupHelp: true).ToRequest().ConfirmsPendingId.ShouldBeNull();
        new AssistantTurnInput("m", pending, Language, SetupHelp: true).ToRequest().SetupHelp.ShouldBeTrue();
        new AssistantTurnInput("m", pending, Language).ToRequest().ConfirmsPendingId.ShouldBe(pending);
        new AssistantTurnInput("m", pending, Language).ToRequest().SetupHelp.ShouldBeFalse();
        new AssistantTurnInput("m", pending, Language).ToRequest().Language.ShouldBe(Language);
    }

    [Test]
    public void The_string_form_of_a_turn_shows_no_message_text()
    {
        new AssistantTurnInput("a secret question", null, Language, SetupHelp: true).ToString().ShouldNotContain("secret");
        new AssistantTurnInput("a secret question", null, Language, SetupHelp: true).ToRequest().ToString().ShouldNotContain("secret");
    }
}
