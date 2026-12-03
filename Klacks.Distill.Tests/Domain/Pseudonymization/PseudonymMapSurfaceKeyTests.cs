// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;
using Shouldly;
using static Klacks.Distill.Tests.Domain.Pseudonymization.PseudonymTestSupport;

namespace Klacks.Distill.Tests.Domain.Pseudonymization;

/// <summary>
/// A map that outlives one dictionary (the map of one MCP token, the dictionary built fresh for every call) keeps a person's token: name
/// entries are known by their surface, not by the object. A token minted with the first dictionary still restores after the second.
/// When a name part is shared in one dictionary and belongs to one name in the other, in either order, every token the map hands out
/// restores (the part is minted when the entry comes again). Entries of two dictionaries that share a surface share the token. Running
/// out of numbers throws the dedicated exception, which is still an <see cref="InvalidOperationException"/>.
/// </summary>
[TestFixture]
public partial class PseudonymMapSurfaceKeyTests
{
    private static readonly string[] Senders = ["Anna Meier", "Hans Müller"];

    [Test]
    public void The_same_sender_keeps_the_same_token_over_two_dictionary_builds()
    {
        var map = new PseudonymMap();

        var first = Forward("Anna Meier wrote, Meier again", Dictionary(Senders), map);
        var second = Forward("Hans Müller and Anna Meier, Meier again", Dictionary(Senders), map);

        first.ShouldBe("NAME-0001 wrote, NAME-0001-2 again");
        second.ShouldBe("NAME-0002 and NAME-0001, NAME-0001-2 again");
    }

    [Test]
    public void A_token_minted_with_the_first_dictionary_restores_after_the_second()
    {
        var map = new PseudonymMap();
        var first = Forward("Anna Meier", Dictionary(Senders), map);

        Forward("Hans Müller", Dictionary(Senders), map);

        Restore(first, map).ShouldBe("Anna Meier");
        new PseudonymSession(Dictionary(Senders), map)
            .RestoreValues(new Dictionary<string, object?> { ["sender"] = first }, out var refused)["sender"].ShouldBe("Anna Meier");
        refused.ShouldBeFalse();
    }

    [Test]
    public void Two_sessions_over_one_map_mint_into_the_same_map()
    {
        var map = new PseudonymMap();

        var first = new PseudonymSession(Dictionary(Senders), map).PseudonymizeText("Anna Meier");
        var second = new PseudonymSession(Dictionary(Senders), map).PseudonymizeText("Anna Meier");

        second.ShouldBe(first);
        map.TokenCount.ShouldBeGreaterThan(0);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void A_part_shared_in_one_dictionary_and_unique_in_the_other_restores_in_either_order(bool sharedFirst)
    {
        var shared = Dictionary(["Anna Meier", "Peter Meier"]);
        var unique = Dictionary(["Anna Meier"]);
        const string Text = "Anna Meier met Meier and Anna";
        var map = new PseudonymMap();

        var outputs = sharedFirst
            ? new[] { Forward(Text, shared, map), Forward(Text, unique, map) }
            : new[] { Forward(Text, unique, map), Forward(Text, shared, map) };

        var tokens = outputs.SelectMany(output => Token().Matches(output).Select(match => match.Value)).Distinct().ToList();
        tokens.ShouldNotBeEmpty();
        tokens.Where(token => !map.TryRestore(token, out _)).ShouldBeEmpty();
        Restore(outputs[0], map).ShouldBe(Text);
        Restore(outputs[1], map).ShouldBe(Text);
    }

    [Test]
    public void A_one_word_sender_and_the_same_word_as_a_shared_part_share_one_token()
    {
        var map = new PseudonymMap();

        var asSender = Forward("Meier", Dictionary(["Meier"]), map);
        var asSharedPart = Forward("Meier", Dictionary(["Anna Meier", "Peter Meier"]), map);

        asSharedPart.ShouldBe(asSender);
        Restore(asSharedPart, map).ShouldBe("Meier");
    }

    [Test]
    public void The_highest_ordinal_follows_the_busiest_kind()
    {
        var map = new PseudonymMap();
        map.TokenFor(PseudonymKind.Mail, "a@example.ch");
        map.TokenFor(PseudonymKind.Mail, "b@example.ch");
        map.TokenFor(PseudonymKind.Phone, "+41 79 000 00 00");

        map.HighestOrdinal.ShouldBe(2);
    }

    [Test]
    public void Running_out_of_numbers_throws_the_dedicated_exception_without_a_value()
    {
        var map = new PseudonymMap();
        for (var ordinal = 1; ordinal <= PseudonymDefaults.MaxOrdinal; ordinal++)
        {
            map.TokenFor(PseudonymKind.Mail, $"v{ordinal}@example.ch");
        }

        var thrown = Should.Throw<PseudonymOrdinalLimitException>(() => map.TokenFor(PseudonymKind.Mail, "last@example.ch"));

        thrown.ShouldBeAssignableTo<InvalidOperationException>();
        thrown.Message.ShouldBe(PseudonymDefaults.OrdinalLimitError);
    }

    [GeneratedRegex(@"\b(?:NAME|MAIL|TEL|URL|IBAN|AHV|REF)-\d{4}(?:-\d+)?\b")]
    private static partial Regex Token();
}
