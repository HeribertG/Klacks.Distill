// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;
using Shouldly;

namespace Klacks.Distill.Tests.Domain.Pseudonymization;

/// <summary>
/// The one owner of the pseudonymisation of a turn: it pseudonymises every raw input once (the owner's message, a stored history
/// message, a tool result), never touches text that Distill wrote itself, restores answers and tool arguments with the same map, and keeps
/// a token it minted in round one byte for byte the same in round two. The pass-through session leaves the text alone and gives the
/// same structure.
/// </summary>
[TestFixture]
public class PseudonymSessionTests
{
    private const string Host = "imap.mail-host.example";

    private static readonly PseudonymDictionary Dictionary =
        PseudonymDictionary.Build(["Anna Meier", "Hans Müller", "Slack"], [Host], []);

    [Test]
    public void A_token_minted_once_is_never_neutralised_again()
    {
        var session = new PseudonymSession(Dictionary);

        var roundOne = session.PseudonymizeText("Anna Meier wrote to hans@example.ch");
        var roundTwo = session.PseudonymizeValues(new { Sender = "Anna Meier", Mail = "hans@example.ch" }, distillAuthored: false)!.AsObject();

        roundOne.ShouldBe("NAME-0001 wrote to MAIL-0001");
        roundTwo["sender"]!.GetValue<string>().ShouldBe("NAME-0001");
        roundTwo["mail"]!.GetValue<string>().ShouldBe("MAIL-0001");
        session.PseudonymizeText(roundOne).ShouldContain(PseudonymDefaults.NeutralisedSeparator.ToString());
    }

    [Test]
    public void Distill_authored_values_never_meet_the_dictionary()
    {
        var session = new PseudonymSession(Dictionary);

        var node = session.PseudonymizeValues(new { Title = "Slack connects Anna Meier", Count = 2 }, distillAuthored: true)!.AsObject();

        node["title"]!.GetValue<string>().ShouldBe("Slack connects Anna Meier");
        node["count"]!.GetValue<int>().ShouldBe(2);
        session.PseudonymizeText("Slack").ShouldBe("NAME-0001");
    }

    [Test]
    public void An_account_display_name_that_is_the_host_is_masked_and_a_plain_name_stays()
    {
        var session = new PseudonymSession(Dictionary);
        var accounts = new[] { new { AccountName = Host, Kind = "Mail" }, new { AccountName = "Work", Kind = "Mail" } };

        var node = session.PseudonymizeValues(new { Items = accounts }, distillAuthored: false)!.AsObject();

        node["items"]![0]!["accountName"]!.GetValue<string>().ShouldBe("NAME-0001");
        node["items"]![1]!["accountName"]!.GetValue<string>().ShouldBe("Work");
    }

    [Test]
    public void The_answer_and_the_tool_arguments_come_back_with_the_real_values()
    {
        var session = new PseudonymSession(Dictionary);
        session.PseudonymizeText("Anna Meier hans@example.ch");
        var arguments = new Dictionary<string, object?> { ["words"] = "NAME-0001", ["take"] = 3L };

        session.RestoreText("NAME-0001 and MAIL-0001").ShouldBe("Anna Meier and hans@example.ch");
        var restored = session.RestoreValues(arguments, out var refused);

        refused.ShouldBeFalse();
        restored["words"].ShouldBe("Anna Meier");
        restored["take"].ShouldBe(3L);
    }

    [Test]
    public void A_forged_token_in_the_arguments_refuses_the_call()
    {
        var session = new PseudonymSession(Dictionary);
        session.PseudonymizeText("Anna Meier");

        session.RestoreValues(new Dictionary<string, object?> { ["words"] = "NAME-0002" }, out var refused);

        refused.ShouldBeTrue();
    }

    [Test]
    public void The_stream_restorers_of_a_session_share_its_map()
    {
        var session = new PseudonymSession(Dictionary);
        session.PseudonymizeText("Anna Meier");
        var restorer = session.CreateStreamRestorer();

        var output = restorer.Push("NAME-00").Concat(restorer.Push("01!")).Concat(restorer.Flush());

        string.Concat(output).ShouldBe("Anna Meier!");
    }

    [Test]
    public void The_pass_through_session_leaves_everything_alone_and_gives_the_same_structure()
    {
        var passThrough = new PassThroughPseudonymSession();
        var raw = new { Sender = "Anna Meier", Count = 2, Kind = Mode.Open };

        passThrough.PseudonymizeText("Anna Meier NAME-0001").ShouldBe("Anna Meier NAME-0001");
        passThrough.RestoreText("NAME-0001").ShouldBe("NAME-0001");
        var node = passThrough.PseudonymizeValues(raw, distillAuthored: false)!.AsObject();
        node.ToJsonString().ShouldBe(JsonSerializer.Serialize(new { sender = "Anna Meier", count = 2, kind = "Open" }));
        var arguments = new Dictionary<string, object?> { ["words"] = "NAME-0009" };
        passThrough.RestoreValues(arguments, out var refused).ShouldBe(arguments);
        refused.ShouldBeFalse();
        passThrough.IsActive.ShouldBeFalse();
        new PseudonymSession(Dictionary).IsActive.ShouldBeTrue();
    }

    [Test]
    public void The_string_form_of_a_session_prints_no_value()
    {
        var session = new PseudonymSession(Dictionary);
        session.PseudonymizeText("Anna Meier hans@example.ch");

        session.ToString().ShouldNotContain("Meier");
        session.ToString().ShouldNotContain("hans");
    }

    [Test]
    public void An_identity_field_is_masked_as_a_whole_although_the_dictionary_does_not_know_it()
    {
        var session = new PseudonymSession(PseudonymDictionary.Empty);

        var name = session.PseudonymizeIdentity("Hans Müller");
        var address = session.PseudonymizeIdentity("hans@example.ch");
        var again = session.PseudonymizeIdentity("Hans Müller");

        name.ShouldBe("NAME-0001");
        again.ShouldBe(name);
        address.ShouldBe("MAIL-0001");
        session.RestoreText(name).ShouldBe("Hans Müller");
        session.RestoreText(address).ShouldBe("hans@example.ch");
    }

    [Test]
    public void An_identity_field_the_dictionary_knows_keeps_the_token_of_the_text_pass()
    {
        var session = new PseudonymSession(Dictionary);
        var fromText = session.PseudonymizeText("Anna Meier");

        session.PseudonymizeIdentity("Anna Meier").ShouldBe(fromText);
    }

    [Test]
    public void An_identity_field_that_is_only_partly_known_is_masked_whole()
    {
        var session = new PseudonymSession(Dictionary);

        var masked = session.PseudonymizeIdentity("Anna Meier-Huber");

        masked.ShouldNotContain("Huber");
        masked.ShouldNotContain("Meier");
        session.RestoreText(masked).ShouldBe("Anna Meier-Huber");
    }

    [Test]
    public void Restored_text_is_masked_again_with_every_surface_the_turn_minted_also_those_the_dictionary_does_not_know()
    {
        var session = new PseudonymSession(PseudonymDictionary.Empty);
        session.PseudonymizeIdentity("Peter Zufall");
        session.PseudonymizeText("write to p@example.ch");

        var again = session.PseudonymizeRestored("Peter Zufall wrote from p@example.ch; Peter Zufalls note; Zufall alone; Peter Zufallson");

        again.ShouldBe("NAME-0001 wrote from MAIL-0001; NAME-0001s note; Zufall alone; Peter Zufallson");
        session.RestoreText(again).ShouldBe("Peter Zufall wrote from p@example.ch; Peter Zufalls note; Zufall alone; Peter Zufallson");
    }

    [Test]
    public void Restored_text_of_a_dictionary_name_goes_back_to_the_token_it_came_from()
    {
        var session = new PseudonymSession(Dictionary);
        var first = session.PseudonymizeText("Anna Meier and Meier");

        session.PseudonymizeRestored("Anna Meier called Hans Müller").ShouldBe("NAME-0001 called NAME-0002");
        first.ShouldBe("NAME-0001 and NAME-0001-2");
    }

    [Test]
    public void The_pass_through_session_gives_restored_text_back_unchanged()
    {
        new PassThroughPseudonymSession().PseudonymizeRestored("Peter Zufall").ShouldBe("Peter Zufall");
    }

    [Test]
    public void An_empty_identity_field_stays_empty_and_the_pass_through_session_leaves_it_alone()
    {
        new PseudonymSession(Dictionary).PseudonymizeIdentity("  ").ShouldBe("  ");
        new PassThroughPseudonymSession().PseudonymizeIdentity("Anna Meier").ShouldBe("Anna Meier");
    }

    [TestCase("Write to hans@example.ch")]
    [TestCase("Call 079 123 45 67 today")]
    [TestCase("See https://example.org/x")]
    [TestCase("Anna Meier asked")]
    [TestCase("host imap.mail-host.example is down")]
    public void An_unmasked_value_is_detected_without_replacing_anything(string text)
    {
        new PseudonymSession(Dictionary).ContainsUnmaskedValue(text).ShouldBeTrue();
    }

    [TestCase("NAME-0001 wrote to MAIL-0002 about REF-0003")]
    [TestCase("Budget 10000000 tokens, due 2026-12-01 at 12:30, CHF 1'250.50")]
    [TestCase("Nothing personal here")]
    [TestCase("")]
    public void Tokens_numbers_dates_and_plain_text_are_no_unmasked_value(string text)
    {
        new PseudonymSession(Dictionary).ContainsUnmaskedValue(text).ShouldBeFalse();
    }

    [Test]
    public void The_pass_through_session_never_reports_an_unmasked_value()
    {
        new PassThroughPseudonymSession().ContainsUnmaskedValue("hans@example.ch").ShouldBeFalse();
    }

    private enum Mode
    {
        Open,
    }
}
