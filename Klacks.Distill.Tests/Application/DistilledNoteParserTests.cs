// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class DistilledNoteParserTests
{
    private const string Valid =
        """{"topic":"Offer for the roof","gist":"Anna sends the offer and wants a decision.","expectedAction":"Accept or decline","deadline":"2026-12-04","importance":4,"reason":"Decision with a date","language":"en"}""";

    [Test]
    public void A_valid_object_is_parsed()
    {
        DistilledNoteParser.TryParse(Valid, out var note).ShouldBeTrue();

        note!.Topic.ShouldBe("Offer for the roof");
        note.ExpectedAction.ShouldBe("Accept or decline");
        note.Deadline.ShouldBe(new DateOnly(2026, 12, 4));
        note.Importance.ShouldBe(4);
        note.Language.ShouldBe("en");
    }

    [Test]
    public void Text_around_the_object_is_ignored()
    {
        DistilledNoteParser.TryParse("```json\n" + Valid + "\n```", out var note).ShouldBeTrue();

        note!.Importance.ShouldBe(4);
    }

    [Test]
    public void Null_action_and_null_deadline_are_allowed()
    {
        var json = """{"topic":"t","gist":"g","expectedAction":null,"deadline":null,"importance":1,"reason":"r","language":"de"}""";

        DistilledNoteParser.TryParse(json, out var note).ShouldBeTrue();

        note!.ExpectedAction.ShouldBeNull();
        note.Deadline.ShouldBeNull();
    }

    [TestCase("""{"topic":"t","gist":"g","importance":9,"reason":"r","language":"en"}""")]
    [TestCase("""{"topic":"t","gist":"g","importance":0,"reason":"r","language":"en"}""")]
    [TestCase("""{"topic":"t","gist":"","importance":3,"reason":"r","language":"en"}""")]
    [TestCase("""{"topic":"","gist":"g","importance":3,"reason":"r","language":"en"}""")]
    [TestCase("""{"topic":"t","gist":"g","importance":"high","reason":"r","language":"en"}""")]
    [TestCase("""{"topic":"t","gist":"g","deadline":"next Friday","importance":3,"reason":"r","language":"en"}""")]
    [TestCase("I cannot help with that.")]
    [TestCase("{ not json }")]
    [TestCase("")]
    public void Invalid_output_is_rejected(string content)
    {
        DistilledNoteParser.TryParse(content, out var note).ShouldBeFalse();

        note.ShouldBeNull();
    }
}
