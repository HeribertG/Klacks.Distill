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

    private enum Mode
    {
        Open,
    }
}
