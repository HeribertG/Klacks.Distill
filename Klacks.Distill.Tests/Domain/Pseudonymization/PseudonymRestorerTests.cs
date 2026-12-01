// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Nodes;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;
using Shouldly;
using static Klacks.Distill.Tests.Domain.Pseudonymization.PseudonymTestSupport;

namespace Klacks.Distill.Tests.Domain.Pseudonymization;

/// <summary>
/// The return path: tokens are put back only in their canonical form and only when the turn minted them, the neutraliser catches every
/// shape the restorer accepts, and the structural walk keeps numbers, ids and enums apart from the text rules.
/// </summary>
[TestFixture]
public class PseudonymRestorerTests
{
    private const char Hyphen = PseudonymDefaults.NeutralisedSeparator;
    private const int TakeValue = 5;

    private static readonly PseudonymDictionary People = Dictionary(names: ["Anna Meier", "Hans Müller"]);

    [Test]
    public void Restore_returns_the_surface_form()
    {
        var map = new PseudonymMap();
        Forward("Anna Meier, Hans Müller, Meier", People, map);

        Restore("NAME-0001 and NAME-0001-2 and NAME-0002-1 and NAME-0002", map).ShouldBe("Anna Meier and Meier and Hans and Hans Müller");
    }

    [Test]
    public void A_pattern_value_comes_back_in_its_exact_spelling()
    {
        var map = new PseudonymMap();
        Forward("Anna@Example.CH and https://Example.org/Path and +41 44 123 45 67", People, map);

        Restore("MAIL-0001 URL-0001 TEL-0001", map).ShouldBe("Anna@Example.CH https://Example.org/Path +41 44 123 45 67");
    }

    [Test]
    public void Restore_ignores_unknown_and_non_canonical_tokens()
    {
        var map = new PseudonymMap();
        Forward("Anna Meier", People, map);
        var text = $"NAME-0001, NAME-0009, name-0001, NAME-1, NAME_0001, NAME{Hyphen}0001, xNAME-0001, NAME-00011, NAME-0001x";

        var restored = PseudonymRestorer.RestoreText(text, map, out var unknown);

        restored.ShouldBe($"Anna Meier, NAME-0009, name-0001, NAME-1, NAME_0001, NAME{Hyphen}0001, xNAME-0001, NAME-00011, NAME-0001x");
        unknown.ShouldBe(1);
    }

    [Test]
    public void A_token_the_turn_never_minted_is_unknown_even_for_a_name_of_the_dictionary()
    {
        var map = new PseudonymMap();

        PseudonymRestorer.RestoreText("NAME-0001 MAIL-0001", map, out var unknown).ShouldBe("NAME-0001 MAIL-0001");
        unknown.ShouldBe(2);
    }

    [Test]
    public void A_possessive_ending_stays_after_the_restored_name_but_only_for_names()
    {
        var map = new PseudonymMap();
        Forward("Anna Meier a@example.ch", People, map);

        Restore("NAME-0001s Mail and MAIL-0001s", map).ShouldBe("Anna Meiers Mail and MAIL-0001s");
    }

    [Test]
    public void The_prefix_lists_of_the_patterns_and_the_defaults_agree()
    {
        PseudonymTokenShape.PrefixAlternation.Split('|').ShouldBe(PseudonymDefaults.AllPrefixes, ignoreOrder: true);
        PseudonymDefaults.MaxHoldbackChars.ShouldBe(PseudonymDefaults.AllPrefixes.Max(prefix => prefix.Length) + "-0001-1s".Length);
    }

    [Test]
    public void Every_shape_the_restorer_accepts_is_neutralised_in_foreign_text()
    {
        var map = new PseudonymMap();
        foreach (var kind in Enum.GetValues<PseudonymKind>())
        {
            map.TokenFor(kind, $"value-{kind}");
        }

        var separators = new[] { "-", "_", " ", string.Empty, Hyphen.ToString() };
        var shapes = new List<string>();
        foreach (var prefix in PseudonymDefaults.AllPrefixes)
        {
            var spellings = new[] { prefix, prefix.ToLowerInvariant(), char.ToUpperInvariant(prefix[0]) + prefix[1..].ToLowerInvariant() };
            foreach (var separator in separators)
            {
                foreach (var spelling in spellings)
                {
                    shapes.Add(spelling + separator + "0001");
                    shapes.Add(spelling + separator + "0001-1");
                    shapes.Add(spelling + separator + "0001s");
                }
            }
        }

        foreach (var shape in shapes)
        {
            var foreign = $"before {shape} after, (x{shape}) {shape}.";
            var neutralised = PseudonymTokenNeutralizer.Neutralize(foreign);

            PseudonymRestorer.RestoreText(neutralised, map, out var unknown).ShouldBe(neutralised, shape);
            unknown.ShouldBe(0, shape);
            PseudonymTokenNeutralizer.Neutralize(neutralised).ShouldBe(neutralised, shape);
        }
    }

    [Test]
    public void The_neutraliser_changes_the_canonical_form_and_leaves_ordinary_text_alone()
    {
        PseudonymTokenNeutralizer.Neutralize("NAME-0001").ShouldBe($"NAME{Hyphen}0001");
        PseudonymTokenNeutralizer.Neutralize("Please name 12 items, NAME-00012, XNAME-0001 and nameless").ShouldBe(
            $"Please name 12 items, NAME-00012, XNAME-0001 and nameless");
        PseudonymTokenNeutralizer.Neutralize(string.Empty).ShouldBe(string.Empty);
    }

    [Test]
    public void Structural_walk_pseudonymises_every_string_value_and_leaves_numbers_ids_and_enums()
    {
        var map = new PseudonymMap();
        var id = Guid.Parse("12345678-1234-1234-1234-123456789012");
        var raw = new
        {
            Id = id,
            Kind = NoteKindSample.Request,
            Importance = TakeValue,
            Deadline = new DateOnly(2026, 12, 1),
            Subject = "Anna Meier wrote",
            Tags = new[] { "x@example.ch", "plain" },
            Nested = new { Sender = "Anna Meier", Count = 2 },
            Lookup = new Dictionary<string, object?> { ["Name"] = "Hans Müller", ["Missing"] = null },
        };

        var node = PseudonymValueWalker.Walk(raw, text => PseudonymTextPseudonymizer.Pseudonymize(text, People, map));

        var json = node!.AsObject();
        json["id"]!.GetValue<string>().ShouldBe(id.ToString());
        json["kind"]!.GetValue<string>().ShouldBe("Request");
        json["importance"]!.GetValue<int>().ShouldBe(TakeValue);
        json["deadline"]!.GetValue<string>().ShouldBe("2026-12-01");
        json["subject"]!.GetValue<string>().ShouldBe("NAME-0001 wrote");
        json["tags"]!.AsArray().Select(item => item!.GetValue<string>()).ShouldBe(["MAIL-0001", "plain"]);
        json["nested"]!["sender"]!.GetValue<string>().ShouldBe("NAME-0001");
        json["nested"]!["count"]!.GetValue<int>().ShouldBe(2);
        json["lookup"]!["Name"]!.GetValue<string>().ShouldBe("NAME-0002");
        json["lookup"]!["Missing"].ShouldBeNull();
    }

    [Test]
    public void The_walk_of_a_scalar_and_of_null_works()
    {
        PseudonymValueWalker.Walk(null, text => text).ShouldBeNull();
        PseudonymValueWalker.Walk("a@example.ch", text => text.ToUpperInvariant())!.GetValue<string>().ShouldBe("A@EXAMPLE.CH");
        PseudonymValueWalker.Walk(7, text => text)!.GetValue<int>().ShouldBe(7);
    }

    [Test]
    public void Structural_restore_of_arguments_restores_strings_of_a_stream_accumulated_call()
    {
        var map = new PseudonymMap();
        Forward("Anna Meier a@example.ch", People, map);
        var arguments = FromModel("{\"words\":\"NAME-0001\",\"take\":5,\"flag\":true,\"nested\":{\"x\":\"MAIL-0001\",\"list\":[\"NAME-0001-2\",3]}}");

        var restored = PseudonymValueWalker.RestoreArguments(arguments, map, out var refused);

        refused.ShouldBeFalse();
        restored["words"].ShouldBe("Anna Meier");
        ((JsonElement)restored["take"]!).GetInt32().ShouldBe(TakeValue);
        ((JsonElement)restored["flag"]!).GetBoolean().ShouldBeTrue();
        var nested = (JsonElement)restored["nested"]!;
        nested.GetProperty("x").GetString().ShouldBe("a@example.ch");
        nested.GetProperty("list")[0].GetString().ShouldBe("Meier");
        nested.GetProperty("list")[1].GetInt32().ShouldBe(3);
    }

    [Test]
    public void Structural_restore_of_arguments_refuses_an_unknown_canonical_token()
    {
        var map = new PseudonymMap();
        Forward("Anna Meier", People, map);

        PseudonymValueWalker.RestoreArguments(FromModel("{\"words\":\"NAME-0009\"}"), map, out var refusedTop).ShouldNotBeNull();
        PseudonymValueWalker.RestoreArguments(FromModel("{\"nested\":{\"x\":[\"fine\",\"MAIL-0001\"]}}"), map, out var refusedNested).ShouldNotBeNull();
        PseudonymValueWalker.RestoreArguments(FromModel("{\"words\":\"NAME-0001\",\"other\":\"free text\"}"), map, out var refusedKnown).ShouldNotBeNull();

        refusedTop.ShouldBeTrue();
        refusedNested.ShouldBeTrue();
        refusedKnown.ShouldBeFalse();
    }

    [Test]
    public void Plain_clr_strings_in_arguments_are_restored_too()
    {
        var map = new PseudonymMap();
        Forward("Anna Meier", People, map);
        var arguments = new Dictionary<string, object?> { ["words"] = "NAME-0001", ["take"] = 3L };

        var restored = PseudonymValueWalker.RestoreArguments(arguments, map, out var refused);

        refused.ShouldBeFalse();
        restored["words"].ShouldBe("Anna Meier");
        restored["take"].ShouldBe(3L);
    }

    private static Dictionary<string, object?> FromModel(string json) =>
        JsonSerializer.Deserialize<Dictionary<string, object>>(json)!.ToDictionary(pair => pair.Key, pair => (object?)pair.Value);

    private enum NoteKindSample
    {
        Request,
    }
}
