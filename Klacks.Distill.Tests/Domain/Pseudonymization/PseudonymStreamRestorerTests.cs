// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;
using Shouldly;
using static Klacks.Distill.Tests.Domain.Pseudonymization.PseudonymTestSupport;

namespace Klacks.Distill.Tests.Domain.Pseudonymization;

/// <summary>
/// The return path of a streamed answer: a token split over chunks is restored, a tail that can still grow into a token is held back
/// for at most the longest token, held text is released when it is decided or at the end, a tool-call marker releases the held text
/// first, and any chunking gives the same text as restoring the whole answer.
/// </summary>
[TestFixture]
public class PseudonymStreamRestorerTests
{
    private const int RandomRuns = 300;
    private const int RandomSeed = 17;
    private const int MaxChunkChars = 7;
    private const string Whole = "Hello NAME-0003, write to MAIL-0001 or NAME-0003-1. NAMES are not NAME-0009 nor NAME-0003s Team, REF-0001x, xNAME-0003.";

    private static readonly PseudonymDictionary People = Dictionary(names: ["Aaa Bbb", "Ccc Ddd", "Anna Meier"]);

    private PseudonymMap _map = null!;

    [SetUp]
    public void SetUp()
    {
        _map = new PseudonymMap();
        Forward("Aaa Bbb Ccc Ddd Anna Meier a@example.ch", People, _map);
    }

    [Test]
    public void A_token_split_over_chunks_is_restored()
    {
        Run("N", "AME-00", "03").ShouldBe("Anna Meier");
        Run("Hi NAM", "E-0003-", "2 there").ShouldBe("Hi Meier there");
    }

    [Test]
    public void A_held_tail_is_released_at_the_end()
    {
        var restorer = new PseudonymStreamRestorer(_map);

        restorer.Push("see NAME-00").ToList().ShouldBe(["see "]);
        restorer.Flush().ToList().ShouldBe(["NAME-00"]);
    }

    [Test]
    public void A_prefix_that_is_not_a_token_is_released_when_decided()
    {
        var restorer = new PseudonymStreamRestorer(_map);

        restorer.Push("NAME").ToList().ShouldBeEmpty();
        restorer.Push("S are").ToList().ShouldBe(["NAMES are"]);
        restorer.PendingLength.ShouldBe(0);
    }

    [Test]
    public void A_complete_token_at_the_end_is_held_until_the_next_character_decides_it()
    {
        var restorer = new PseudonymStreamRestorer(_map);

        restorer.Push("NAME-0003").ToList().ShouldBeEmpty();
        restorer.Push("s ").ToList().ShouldBe(["Anna Meiers "]);
    }

    [Test]
    public void Holdback_never_exceeds_the_longest_token()
    {
        var random = new Random(RandomSeed);
        for (var run = 0; run < RandomRuns; run++)
        {
            var restorer = new PseudonymStreamRestorer(_map);
            foreach (var chunk in Chunks(Whole, random))
            {
                restorer.Push(chunk).ToList();
                restorer.PendingLength.ShouldBeLessThanOrEqualTo(PseudonymDefaults.MaxHoldbackChars);
            }
        }
    }

    [Test]
    public void Any_chunking_gives_the_text_of_restoring_the_whole_answer()
    {
        var expected = PseudonymRestorer.RestoreText(Whole, _map, out var expectedUnknown);
        var random = new Random(RandomSeed);
        for (var run = 0; run < RandomRuns; run++)
        {
            var restorer = new PseudonymStreamRestorer(_map);
            Drain(restorer, Chunks(Whole, random)).ShouldBe(expected);
            restorer.UnknownCount.ShouldBe(expectedUnknown);
        }
    }

    [Test]
    public void A_tool_call_marker_releases_the_held_text_first_and_passes_unchanged()
    {
        var restorer = new PseudonymStreamRestorer(_map);
        var delta = LLMStreamingTokens.ToolCallPrefix + "{\"index\":0,\"name\":\"list_notes\",\"arguments\":\"{\\\"w\\\":\\\"NAME-0003\\\"}\"}";

        restorer.Push("see NAME-0003").ToList().ShouldBe(["see "]);
        restorer.Push(delta).ToList().ShouldBe(["Anna Meier", delta]);
        restorer.Push(LLMStreamingTokens.ToolCallEnd).ToList().ShouldBe([LLMStreamingTokens.ToolCallEnd]);
    }

    [Test]
    public void A_letter_before_a_chunk_boundary_still_blocks_the_token()
    {
        Run("xN", "AME-0003").ShouldBe("xNAME-0003");
        Run("x", "NAME-0003").ShouldBe("xNAME-0003");
        Run("1", "NAME-0003").ShouldBe("1NAME-0003");
        Run("(", "NAME-0003)").ShouldBe("(Anna Meier)");
    }

    [Test]
    public void Lower_case_text_that_starts_like_a_token_is_not_held()
    {
        var restorer = new PseudonymStreamRestorer(_map);

        restorer.Push("name and mail").ToList().ShouldBe(["name and mail"]);
        restorer.PendingLength.ShouldBe(0);
    }

    private string Run(params string[] chunks) => Drain(new PseudonymStreamRestorer(_map), chunks);

    private static string Drain(PseudonymStreamRestorer restorer, IEnumerable<string> chunks)
    {
        var output = new List<string>();
        foreach (var chunk in chunks)
        {
            output.AddRange(restorer.Push(chunk));
        }

        output.AddRange(restorer.Flush());
        return string.Concat(output);
    }

    private static IEnumerable<string> Chunks(string text, Random random)
    {
        var position = 0;
        while (position < text.Length)
        {
            var length = Math.Min(random.Next(1, MaxChunkChars + 1), text.Length - position);
            yield return text.Substring(position, length);
            position += length;
        }
    }
}
