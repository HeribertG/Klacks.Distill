// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class DistilledNoteParserTests
{
    private const string Valid =
        """{"topic":"Offer for the roof","gist":"Anna sends the offer and wants a decision.","expectedAction":"Accept or decline","deadline":"2026-12-04","importance":4,"reason":"Decision with a date","language":"en","kind":"Request"}""";

    [Test]
    public void A_valid_object_is_parsed()
    {
        DistilledNoteParser.TryParse(Valid, out var note).ShouldBeTrue();

        note!.Topic.ShouldBe("Offer for the roof");
        note.ExpectedAction.ShouldBe("Accept or decline");
        note.Deadline.ShouldBe(new DateOnly(2026, 12, 4));
        note.Importance.ShouldBe(4);
        note.Language.ShouldBe("en");
        note.Kind.ShouldBe(NoteKind.Request);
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
        var json = """{"topic":"t","gist":"g","expectedAction":null,"deadline":null,"importance":1,"reason":"r","language":"de","kind":"Notification"}""";

        DistilledNoteParser.TryParse(json, out var note).ShouldBeTrue();

        note!.ExpectedAction.ShouldBeNull();
        note.Deadline.ShouldBeNull();
    }

    [TestCase(NoteKind.Request, "Request")]
    [TestCase(NoteKind.Reply, "Reply")]
    [TestCase(NoteKind.Notification, "Notification")]
    public void Each_of_the_three_kinds_is_accepted_by_its_exact_name(NoteKind expected, string name)
    {
        var json = $$"""{"topic":"t","gist":"g","importance":3,"reason":"r","language":"en","kind":"{{name}}"}""";

        DistilledNoteParser.TryParse(json, out var note).ShouldBeTrue();

        note!.Kind.ShouldBe(expected);
    }

    [TestCase("""{"topic":"t","gist":"g","importance":3,"reason":"r","language":"en"}""")]
    [TestCase("""{"topic":"t","gist":"g","importance":3,"reason":"r","language":"en","kind":null}""")]
    [TestCase("""{"topic":"t","gist":"g","importance":3,"reason":"r","language":"en","kind":""}""")]
    [TestCase("""{"topic":"t","gist":"g","importance":3,"reason":"r","language":"en","kind":"request"}""")]
    [TestCase("""{"topic":"t","gist":"g","importance":3,"reason":"r","language":"en","kind":"REQUEST"}""")]
    [TestCase("""{"topic":"t","gist":"g","importance":3,"reason":"r","language":"en","kind":" Request"}""")]
    [TestCase("""{"topic":"t","gist":"g","importance":3,"reason":"r","language":"en","kind":"Question"}""")]
    [TestCase("""{"topic":"t","gist":"g","importance":3,"reason":"r","language":"en","kind":"Anfrage"}""")]
    [TestCase("""{"topic":"t","gist":"g","importance":3,"reason":"r","language":"en","kind":0}""")]
    [TestCase("""{"topic":"t","gist":"g","importance":3,"reason":"r","language":"en","kind":2}""")]
    [TestCase("""{"topic":"t","gist":"g","importance":3,"reason":"r","language":"en","kind":["Request"]}""")]
    [TestCase("""{"topic":"t","gist":"g","importance":3,"reason":"r","language":"en","kind":"Request,Reply"}""")]
    public void A_missing_or_unknown_kind_makes_the_note_invalid(string content)
    {
        DistilledNoteParser.TryParse(content, out var note).ShouldBeFalse();

        note.ShouldBeNull();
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
