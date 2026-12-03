// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;
using Klacks.Distill.Api.Application.Assistant;
using Klacks.Distill.Api.Application.Mcp;
using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The second net at the exit of MCP: a masked result that still holds a mail address or a name of the dictionary is withheld; keys,
/// ids, dates, numbers and the released enum words never trip it (also when a sender is named like one); a realistic note list masked by
/// the result masker passes; knowledge written by Distill and every result of the pass-through session pass unchecked.
/// </summary>
[TestFixture]
public class McpOutputNetTests
{
    private static readonly PseudonymDictionary Dictionary =
        PseudonymDictionary.Build(["Anna Meier", "Hans Müller", "Slack", "Mail"], ["anna.meier@example.ch"], []);

    [Test]
    public void A_mail_address_left_in_a_value_is_withheld()
    {
        var result = JsonNode.Parse("""{"items":[{"senderName":"NAME-0001","summary":"write to hans@example.ch"}]}""");

        McpOutputNet.Withholds(new PseudonymSession(Dictionary), result, distillAuthored: false).ShouldBeTrue();
    }

    [Test]
    public void A_dictionary_name_left_in_a_value_is_withheld_also_with_an_umlaut()
    {
        var result = new JsonObject { ["summary"] = "Hans Müller asks for an offer" };

        McpOutputNet.Withholds(new PseudonymSession(Dictionary), result, distillAuthored: false).ShouldBeTrue();
    }

    [Test]
    public void A_key_made_from_a_name_is_withheld()
    {
        var result = new JsonObject { ["Hans Müller"] = 3 };

        McpOutputNet.Withholds(new PseudonymSession(Dictionary), result, distillAuthored: false).ShouldBeTrue();
    }

    [Test]
    public void Keys_ids_dates_numbers_and_released_enum_words_never_trip_the_net()
    {
        var result = JsonNode.Parse("""
            {"Slack":"NAME-0001","items":[{"id":"6f1c2a9e-1234-4abc-9def-0123456789ab","platform":"Slack","kind":"Mail",
            "receivedUtc":"2026-12-03T09:15:00Z","importance":3,"done":false,"messageId":"9d8e7f60-0000-4000-8000-000000000001"}]}
            """);

        McpOutputNet.Withholds(new PseudonymSession(Dictionary), result, distillAuthored: false).ShouldBeFalse();
    }

    [Test]
    public void A_realistic_note_list_masked_by_the_result_masker_passes()
    {
        var session = new PseudonymSession(Dictionary);
        var data = new
        {
            Items = new[]
            {
                new
                {
                    Id = Guid.NewGuid(),
                    SenderName = "Anna Meier",
                    SenderAddress = "anna.meier@example.ch",
                    Subject = "Offerte für Hans Müller, Tel. +41 79 123 45 67",
                    Summary = "Anna Meier bittet um Rückruf bis 2026-12-05 unter anna.meier@example.ch, siehe https://example.ch/offer",
                    Platform = "Mail",
                    State = "Open",
                    ReceivedUtc = new DateTime(2026, 12, 3, 9, 15, 0, DateTimeKind.Utc),
                    Importance = 3,
                },
            },
            TotalCount = 1,
        };

        var masked = AssistantResultMasker.Mask(data, distillAuthored: false, session);

        masked!.ToJsonString().ShouldNotContain("Meier");
        McpOutputNet.Withholds(session, masked, distillAuthored: false).ShouldBeFalse();
    }

    [Test]
    public void Knowledge_with_a_link_and_a_name_passes()
    {
        var result = new JsonObject { ["text"] = "Ask Anna Meier or see https://distill.example/help" };

        McpOutputNet.Withholds(new PseudonymSession(Dictionary), result, distillAuthored: true).ShouldBeFalse();
    }

    [Test]
    public void The_pass_through_session_never_withholds()
    {
        var result = new JsonObject { ["summary"] = "Hans Müller, hans@example.ch" };

        McpOutputNet.Withholds(new PassThroughPseudonymSession(), result, distillAuthored: false).ShouldBeFalse();
    }
}
