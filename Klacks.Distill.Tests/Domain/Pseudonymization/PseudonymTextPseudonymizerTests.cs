// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;
using Shouldly;
using static Klacks.Distill.Tests.Domain.Pseudonymization.PseudonymTestSupport;

namespace Klacks.Distill.Tests.Domain.Pseudonymization;

/// <summary>
/// The forward pass over names: full names and name parts, folding, word boundaries, the stop list, readable service names,
/// literal handles and hosts, the genitive, numbering by first appearance and the neutralising of token-shaped foreign text.
/// </summary>
[TestFixture]
public class PseudonymTextPseudonymizerTests
{
    private const char Hyphen = PseudonymDefaults.NeutralisedSeparator;

    [Test]
    public void A_full_sender_name_is_replaced_case_insensitive_with_word_boundaries()
    {
        var dictionary = Dictionary(names: ["Anna Meier", "Meierhof"]);

        Forward("Mail from Anna Meier and from anna meier.", dictionary).ShouldBe("Mail from NAME-0001 and from NAME-0001.");
        Forward("Meierhof is not Anna Meierhof", Dictionary(names: ["Meier"])).ShouldBe("Meierhof is not Anna Meierhof");
        Forward("Meier and MEIER", Dictionary(names: ["Meier"])).ShouldBe("NAME-0001 and NAME-0001");
    }

    [Test]
    public void A_single_word_sender_written_with_a_capital_is_not_masked_when_the_word_stands_in_lower_case_in_a_sentence()
    {
        var dictionary = Dictionary(names: ["Post", "Meier"]);

        Forward("Post wrote. I will post it, the post is late, POST!", dictionary)
            .ShouldBe("NAME-0001 wrote. I will post it, the post is late, NAME-0001!");
        Forward("meier called", dictionary).ShouldBe("meier called");
    }

    [Test]
    public void A_single_word_sender_stored_in_lower_case_is_masked_in_any_case()
    {
        var dictionary = Dictionary(names: ["jsmith"]);

        Forward("jsmith wrote, JSmith too, Jsmith", dictionary).ShouldBe("NAME-0001 wrote, NAME-0001 too, NAME-0001");
    }

    [Test]
    public void A_multi_word_sender_is_still_masked_in_lower_case()
    {
        Forward("anna meier called", Dictionary(names: ["Anna Meier"])).ShouldBe("NAME-0001 called");
    }

    [Test]
    public void Umlauts_and_accents_are_folded()
    {
        var dictionary = Dictionary(names: ["Hans Müller", "José Álvarez"]);

        Forward("Hans Mueller, Hans Muller, hans müller and Jose Alvarez", dictionary)
            .ShouldBe("NAME-0001, NAME-0001, NAME-0001 and NAME-0002");
    }

    [Test]
    public void A_name_part_of_one_sender_gets_the_suffix_token_and_a_shared_part_its_own()
    {
        var dictionary = Dictionary(names: ["Anna Meier", "Hans Meier", "Peter Keller"]);

        Forward("Anna wrote, Keller too, Meier, Hans Meier", dictionary).ShouldBe("NAME-0001-1 wrote, NAME-0002-2 too, NAME-0003, NAME-0004");
    }

    [Test]
    public void A_part_needs_a_capital_letter_in_the_text_and_in_the_stored_name()
    {
        var dictionary = Dictionary(names: ["Hans van der Meer"]);

        Forward("hans meer and van der", dictionary).ShouldBe("hans meer and van der");
        Forward("Hans Meer and van der", dictionary).ShouldBe("NAME-0001-1 NAME-0001-4 and van der");
        Forward("Hans van der Meer", dictionary).ShouldBe("NAME-0001");
    }

    [Test]
    public void Stop_list_words_and_lowercase_words_are_not_replaced()
    {
        var dictionary = Dictionary(names: ["Service", "Support Team", "Newsletter", "Anna Support"]);

        Forward("Service and Support Team and Newsletter and Support", dictionary).ShouldBe("Service and Support Team and Newsletter and Support");
        Forward("Anna Support wrote, Anna too", dictionary).ShouldBe("NAME-0001 wrote, NAME-0001-1 too");
    }

    [Test]
    public void Very_short_names_are_not_replaced()
    {
        Forward("Li and Ed", Dictionary(names: ["Li", "Ed"])).ShouldBe("Li and Ed");
    }

    [Test]
    public void Verified_service_names_are_not_replaced()
    {
        var dictionary = Dictionary(names: ["GitHub", "Anna Meier", "LinkedIn Ireland"], readable: ["GitHub", "LinkedIn"]);

        Forward("GitHub and github notified Anna Meier", dictionary).ShouldBe("GitHub and github notified NAME-0001");
        Forward("LinkedIn, LinkedIn Ireland, Ireland", dictionary).ShouldBe("LinkedIn, NAME-0001, NAME-0001-2");
    }

    [Test]
    public void A_genitive_ending_stays_in_the_text()
    {
        var dictionary = Dictionary(names: ["Anna Meier"]);

        Forward("Meiers Mail and Annas Termin", dictionary).ShouldBe("NAME-0001-2s Mail and NAME-0001-1s Termin");
    }

    [Test]
    public void Numbering_follows_first_appearance_and_is_stable_for_the_same_input()
    {
        const string text = "Hans Müller wrote to anna@example.ch and Anna Meier replied to hans@example.ch";
        var small = Dictionary(names: ["Anna Meier", "Hans Müller"]);
        var larger = Dictionary(names: ["Zed Alpha", "Anna Meier", "Hans Müller", "Aaron Zulu"]);

        var expected = "NAME-0001 wrote to MAIL-0001 and NAME-0002 replied to MAIL-0002";

        Forward(text, small).ShouldBe(expected);
        Forward(text, small).ShouldBe(expected);
        Forward(text, larger).ShouldBe(expected);
    }

    [Test]
    public void Token_shaped_foreign_text_is_neutralised_before_pseudonymising()
    {
        var forward = Forward("see NAME-0001 and name_0001, MAIL 0002, NAME0001, url-0003 and TEL‑0004");

        forward.ShouldBe($"see NAME{Hyphen}0001 and name{Hyphen}0001, MAIL{Hyphen}0002, NAME{Hyphen}0001, url{Hyphen}0003 and TEL{Hyphen}0004");
    }

    [Test]
    public void A_forged_token_next_to_a_real_one_is_never_restored_to_the_real_value()
    {
        var map = new PseudonymMap();
        var dictionary = Dictionary(names: ["Anna Meier"]);

        var forward = Forward("Anna Meier says NAME-0001", dictionary, map);

        forward.ShouldBe($"NAME-0001 says NAME{Hyphen}0001");
        Restore(forward, map).ShouldBe($"Anna Meier says NAME{Hyphen}0001");
    }

    [Test]
    public void A_name_inside_a_mail_address_does_not_split_the_address()
    {
        var dictionary = Dictionary(names: ["Anna Meier"]);

        Forward("anna.meier@example.ch wrote, Anna Meier too", dictionary).ShouldBe("MAIL-0001 wrote, NAME-0001 too");
    }

    [Test]
    public void A_handle_and_a_host_from_the_literals_are_replaced_as_a_whole()
    {
        var dictionary = Dictionary(literals: ["@anna_m", "imap.mail-host.example", "anna@host", "admin"]);

        Forward("ping @anna_m on imap.mail-host.example (imap.mail-host.example.), anna@host and admin", dictionary)
            .ShouldBe("ping NAME-0001 on NAME-0002 (NAME-0002.), NAME-0003 and admin");
        Forward("mail-host and imap", dictionary).ShouldBe("mail-host and imap");
    }

    [Test]
    public void A_name_the_owner_types_in_lowercase_is_masked_when_it_is_a_multi_word_name_and_stays_when_it_is_one_word_with_a_capital()
    {
        Forward("what did anna meier want", Dictionary(names: ["Anna Meier"])).ShouldBe("what did NAME-0001 want");
        Forward("what did meier want", Dictionary(names: ["Meier"])).ShouldBe("what did meier want");
        Forward("what did Meier want", Dictionary(names: ["Meier"])).ShouldBe("what did NAME-0001 want");
    }

    [Test]
    public void Names_longer_than_four_words_are_masked_by_their_parts_only()
    {
        var dictionary = Dictionary(names: ["Verein Freunde Dorf Alte Muehle"]);

        Forward("Verein Freunde Dorf Alte Muehle", dictionary).ShouldBe("NAME-0001-1 NAME-0001-2 NAME-0001-3 NAME-0001-4 NAME-0001-5");
    }

    [Test]
    public void A_dictionary_word_that_is_a_token_prefix_is_not_replaced_in_front_of_digits()
    {
        var dictionary = Dictionary(names: ["Tel", "Mail"]);

        Forward("Tel-0001 and Mail 0002 and Tel", dictionary).ShouldBe($"Tel{Hyphen}0001 and Mail{Hyphen}0002 and NAME-0001");
    }

    [Test]
    public void An_empty_text_and_an_empty_dictionary_change_nothing()
    {
        Forward(string.Empty).ShouldBe(string.Empty);
        Forward("Plain words only.").ShouldBe("Plain words only.");
    }

    [Test]
    public void The_map_prints_counts_and_no_value()
    {
        var map = new PseudonymMap();
        Forward("secret@example.ch Anna Meier", Dictionary(names: ["Anna Meier"]), map);

        map.ToString().ShouldNotContain("secret");
        map.ToString().ShouldNotContain("Meier");
        Dictionary(names: ["Anna Meier"]).ToString().ShouldNotContain("Meier");
    }

    [Test]
    public void The_map_fails_closed_when_the_ordinals_run_out()
    {
        var map = new PseudonymMap();
        for (var i = 1; i <= PseudonymDefaults.MaxOrdinal; i++)
        {
            map.TokenFor(PseudonymKind.Mail, $"v{i}@example.ch");
        }

        Should.Throw<InvalidOperationException>(() => map.TokenFor(PseudonymKind.Mail, "last@example.ch"))
            .Message.ShouldNotContain("last@example.ch");
    }
}
