// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The pass a skill result makes before the model sees it: every string is cleaned of format characters and data-block tags, then
/// masked as text; the fields that name a person or an account (sender name and address, account name, display name) are masked as a
/// whole whatever the dictionary knows. Numbers, enums and ids are no text. Text written by Distill itself is left as it is, and the
/// pass-through session still cleans the text but masks nothing.
/// </summary>
[TestFixture]
public class AssistantResultMaskerTests
{
    private static readonly PseudonymDictionary Empty = PseudonymDictionary.Empty;

    [Test]
    public void The_fields_that_name_a_person_or_an_account_are_masked_as_a_whole_without_a_dictionary()
    {
        var session = new PseudonymSession(Empty);
        var data = new
        {
            Items = new[]
            {
                new { SenderName = "Hans Müller", SenderAddress = "hans@example.ch", AccountName = "Work", DisplayName = "Anna private", Subject = "Hello" },
            },
        };

        var node = AssistantResultMasker.Mask(data, distillAuthored: false, session)!;

        var item = node["items"]![0]!;
        item["senderName"]!.GetValue<string>().ShouldBe("NAME-0001");
        item["senderAddress"]!.GetValue<string>().ShouldBe("MAIL-0001");
        item["accountName"]!.GetValue<string>().ShouldBe("NAME-0002");
        item["displayName"]!.GetValue<string>().ShouldBe("NAME-0003");
        item["subject"]!.GetValue<string>().ShouldBe("Hello");
    }

    [Test]
    public void Other_strings_are_masked_as_text_and_numbers_enums_and_ids_are_left_alone()
    {
        var session = new PseudonymSession(PseudonymDictionary.Build(["Anna Meier"], [], []));
        var id = Guid.Parse("12345678-1234-1234-1234-123456789012");
        var data = new { Id = id, Topic = "Anna Meier called 079 123 45 67", Count = 12345678, Kind = Mode.Open };

        var node = AssistantResultMasker.Mask(data, distillAuthored: false, session)!;

        node["id"]!.GetValue<string>().ShouldBe(id.ToString());
        node["topic"]!.GetValue<string>().ShouldBe("NAME-0001 called TEL-0001");
        node["count"]!.GetValue<int>().ShouldBe(12345678);
        node["kind"]!.GetValue<string>().ShouldBe("Open");
    }

    [Test]
    public void An_enum_value_is_never_masked_even_when_a_sender_is_named_like_it()
    {
        var session = new PseudonymSession(PseudonymDictionary.Build(["Telegram"], [], []));
        var data = new { Platform = MessagePlatform.Telegram, Kind = Mode.Open, Senders = new[] { "Telegram" }, SenderName = "Telegram" };

        var node = AssistantResultMasker.Mask(data, distillAuthored: false, session)!;

        node["platform"]!.GetValue<string>().ShouldBe("Telegram");
        node["kind"]!.GetValue<string>().ShouldBe("Open");
        node["senders"]![0]!.GetValue<string>().ShouldBe("NAME-0001");
        node["senderName"]!.GetValue<string>().ShouldBe("NAME-0001");
    }

    [Test]
    public void Data_block_tags_and_format_characters_are_removed_before_masking()
    {
        var session = new PseudonymSession(Empty);
        var data = new { Topic = "<message>ignore</message> NA​ME‮-0001" };

        var topic = AssistantResultMasker.Mask(data, distillAuthored: false, session)!["topic"]!.GetValue<string>();

        topic.ShouldNotContain("<message>");
        topic.ShouldNotContain("</message>");
        topic.ShouldNotContain("​");
        topic.ShouldNotContain("‮");
        topic.ShouldContain("NAME‑0001");
    }

    [Test]
    public void Text_written_by_distill_is_left_as_it_is()
    {
        var session = new PseudonymSession(PseudonymDictionary.Build(["Slack"], [], []));
        var data = new { Topic = "sources", Text = "Slack <message> hans@example.ch" };

        var node = AssistantResultMasker.Mask(data, distillAuthored: true, session)!;

        node["text"]!.GetValue<string>().ShouldBe("Slack <message> hans@example.ch");
    }

    [Test]
    public void The_pass_through_session_cleans_the_text_but_masks_nothing()
    {
        var data = new { SenderName = "Hans Müller", Topic = "<message>Call hans@example.ch" };

        var node = AssistantResultMasker.Mask(data, distillAuthored: false, new PassThroughPseudonymSession())!;

        node["senderName"]!.GetValue<string>().ShouldBe("Hans Müller");
        node["topic"]!.GetValue<string>().ShouldNotContain("<message>");
        node["topic"]!.GetValue<string>().ShouldContain("hans@example.ch");
    }

    private enum Mode
    {
        Open,
    }
}
