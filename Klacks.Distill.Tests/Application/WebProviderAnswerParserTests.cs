// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// What becomes of the text a model answers with: only the fixed JSON shape counts, every other URL and field is ignored, a bad
/// candidate is dropped alone, and the provider id is never taken from the answer.
/// </summary>
[TestFixture]
public class WebProviderAnswerParserTests
{
    private const int OverName = 61;
    private const int AtName = 60;
    private const int OverUrl = 201;
    private const int Eleven = 11;

    [Test]
    public void A_valid_answer_gives_one_proposal_per_candidate_with_the_id_derived_from_the_host()
    {
        var text = Answer(
            Candidate("Example AI", "https://api.example.com/v1", "https://docs.example.com/start", true),
            Candidate("Other", "https://llm.other.io", string.Empty, false));

        var parse = WebProviderAnswerParser.Parse(text);

        parse.IsValid.ShouldBeTrue();
        parse.Proposals.Select(proposal => (proposal.ProviderId, proposal.ProviderName, proposal.BaseUrl, proposal.DocsUrl, proposal.RequiresApiKey))
            .ShouldBe(
            [
                ("web-api-example-com", "Example AI", "https://api.example.com/v1/", "https://docs.example.com/start", true),
                ("web-llm-other-io", "Other", "https://llm.other.io/", null, false),
            ]);
        parse.Rejected.ShouldBeEmpty();
    }

    [Test]
    public void A_provider_id_inside_the_answer_is_ignored_so_a_preset_id_can_never_be_smuggled_in()
    {
        var text = "{\"candidates\":[{\"providerId\":\"anthropic\",\"id\":\"google\",\"name\":\"Fake\",\"baseUrl\":\"https://evil.example.com/v1\"," +
                   "\"docsUrl\":\"\",\"requiresApiKey\":true}]}";

        var proposal = WebProviderAnswerParser.Parse(text).Proposals.Single();

        proposal.ProviderId.ShouldBe("web-evil-example-com");
    }

    [Test]
    public void Other_fields_and_other_urls_in_the_answer_are_ignored_and_do_not_reject_the_candidate()
    {
        var text = "{\"note\":\"https://spam.example.net/\",\"candidates\":[{\"name\":\"Ok\",\"baseUrl\":\"https://api.example.com/v1\"," +
                   "\"docsUrl\":\"\",\"requiresApiKey\":true,\"homepage\":\"https://spam.example.net/\",\"sources\":[\"https://spam.example.net/x\"]}]}";

        var parse = WebProviderAnswerParser.Parse(text);

        parse.Proposals.Count.ShouldBe(1);
        parse.Rejected.ShouldBeEmpty();
        JsonSerializer.Serialize(parse.Proposals).ShouldNotContain("spam.example.net");
    }

    [Test]
    public void An_answer_wrapped_in_one_code_fence_is_read_like_the_bare_json()
    {
        var text = "```json\n" + Answer(Candidate("Ok", "https://api.example.com/v1", string.Empty, true)) + "\n```";

        WebProviderAnswerParser.Parse(text).Proposals.Count.ShouldBe(1);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase("Here are some providers: Groq, Together")]
    [TestCase("[]")]
    [TestCase("{\"candidates\":\"none\"}")]
    [TestCase("{\"providers\":[]}")]
    [TestCase("{\"candidates\":[")]
    [TestCase("Sure! {\"candidates\":[]}")]
    public void Anything_that_is_not_the_fixed_json_shape_is_not_a_valid_answer(string? text)
    {
        var parse = WebProviderAnswerParser.Parse(text);

        parse.IsValid.ShouldBeFalse();
        parse.Proposals.ShouldBeEmpty();
    }

    [Test]
    public void An_empty_candidate_list_is_a_valid_answer_without_proposals()
    {
        var parse = WebProviderAnswerParser.Parse("{\"candidates\":[]}");

        parse.IsValid.ShouldBeTrue();
        parse.Proposals.ShouldBeEmpty();
    }

    [Test]
    public void More_than_ten_candidates_keep_the_first_ten_and_count_the_rest_as_too_many()
    {
        var candidates = Enumerable.Range(0, Eleven).Select(index => Candidate($"P{index}", $"https://api{index}.example.com/v1", string.Empty, true));

        var parse = WebProviderAnswerParser.Parse(Answer(candidates.ToArray()));

        parse.Proposals.Count.ShouldBe(WebSearchLimits.MaxCandidates);
        parse.Rejected[WebCandidateRejection.TooMany].ShouldBe(1);
    }

    [Test]
    public void Control_and_format_characters_are_removed_from_the_name_and_a_name_at_the_cap_is_kept()
    {
        var name = new string('n', AtName);
        var text = Answer(
            Candidate("Good‮Name\u0007", "https://a.example.com/v1", string.Empty, true),
            Candidate(name, "https://b.example.com/v1", string.Empty, true));

        WebProviderAnswerParser.Parse(text).Proposals.Select(proposal => proposal.ProviderName).ShouldBe(["GoodName", name]);
    }

    [Test]
    public void A_bad_candidate_is_dropped_alone_with_its_reason_and_the_good_ones_stay()
    {
        var text = Answer(
            Candidate("Good", "https://good.example.com/v1", string.Empty, true),
            Candidate(new string('n', OverName), "https://longname.example.com/v1", string.Empty, true),
            Candidate("\u0007‮", "https://noname.example.com/v1", string.Empty, true),
            Candidate("Plain http", "http://plain.example.com/v1", string.Empty, true),
            Candidate("Loopback", "https://127.0.0.1/v1", string.Empty, true),
            Candidate("This machine", "https://localhost/v1", string.Empty, true),
            Candidate("Long url", "https://long.example.com/" + new string('a', OverUrl), string.Empty, true),
            Candidate("Long docs", "https://longdocs.example.com/v1", "https://longdocs.example.com/" + new string('a', OverUrl), true),
            Candidate("Host too long", "https://" + new string('h', WebSearchLimits.MaxCandidates * 5) + ".example.com/v1", string.Empty, true));

        var parse = WebProviderAnswerParser.Parse(text);

        parse.Proposals.Select(proposal => proposal.ProviderName).ShouldBe(["Good"]);
        parse.Rejected[WebCandidateRejection.BadName].ShouldBe(2);
        parse.Rejected[WebCandidateRejection.BadUrl].ShouldBe(5);
        parse.Rejected[WebCandidateRejection.BadId].ShouldBe(1);
        parse.Rejected.Values.Sum().ShouldBe(8);
    }

    [Test]
    public void A_docs_page_on_another_domain_becomes_null_but_keeps_the_candidate()
    {
        var text = Answer(Candidate("Ok", "https://api.example.com/v1", "https://docs.elsewhere.org/start", true));

        var proposal = WebProviderAnswerParser.Parse(text).Proposals.Single();

        proposal.DocsUrl.ShouldBeNull();
    }

    [Test]
    public void A_candidate_of_the_wrong_shape_is_dropped_as_bad_shape_and_a_missing_key_flag_means_a_key_is_needed()
    {
        var text = "{\"candidates\":[\"just a string\",{\"name\":5,\"baseUrl\":\"https://a.example.com/v1\"}," +
                   "{\"name\":\"NoFlag\",\"baseUrl\":\"https://b.example.com/v1\"}," +
                   "{\"name\":\"BadFlag\",\"baseUrl\":\"https://c.example.com/v1\",\"requiresApiKey\":\"yes\"}]}";

        var parse = WebProviderAnswerParser.Parse(text);

        parse.Proposals.Select(proposal => (proposal.ProviderName, proposal.RequiresApiKey)).ShouldBe([("NoFlag", true)]);
        parse.Rejected[WebCandidateRejection.BadShape].ShouldBe(3);
    }

    private static string Candidate(string name, string baseUrl, string docsUrl, bool requiresApiKey) =>
        JsonSerializer.Serialize(new { name, baseUrl, docsUrl, requiresApiKey });

    private static string Answer(params string[] candidates) => "{\"candidates\":[" + string.Join(',', candidates) + "]}";
}
