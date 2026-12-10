// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Models;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The refiner always applies the name list (the owner's entries before the built-in ones) and asks for the AI correction only when it
/// is asked for; the correction gets the terms of the list, and a correction that gives nothing or
/// fails keeps the text of the name list.
/// </summary>
[TestFixture]
public class SpeechTranscriptRefinerTests
{
    private const string German = "de";

    private ISpeechGlossaryRepository _glossary = null!;
    private ISpeechAiCorrector _corrector = null!;
    private List<SpeechGlossaryEntry> _own = null!;

    [SetUp]
    public void SetUp()
    {
        _own = [];
        _glossary = Substitute.For<ISpeechGlossaryRepository>();
        _glossary.ListAsync(Arg.Any<CancellationToken>()).Returns(_ => Task.FromResult<IReadOnlyList<SpeechGlossaryEntry>>(_own));
        _corrector = Substitute.For<ISpeechAiCorrector>();
        _corrector.CorrectAsync(default!, default!, default!, default).ReturnsForAnyArgs(Task.FromResult<string?>(null));
    }

    [Test]
    public async Task Without_the_wish_of_the_caller_only_the_name_list_applies_and_no_model_is_asked()
    {
        (await Create().RefineAsync("Was kann Distel", German, false, CancellationToken.None)).ShouldBe("Was kann Distill");

        await _corrector.DidNotReceiveWithAnyArgs().CorrectAsync(default!, default!, default!, default);
    }

    [Test]
    public async Task An_owner_entry_rewrites_its_mishearing_before_the_built_in_one()
    {
        _own.Add(new SpeechGlossaryEntry { Id = Guid.NewGuid(), Term = "Dieter Distel", Mishearings = ["Distel"] });

        (await Create().RefineAsync("Was kann Distel", German, false, CancellationToken.None)).ShouldBe("Was kann Dieter Distel");
    }

    [Test]
    public async Task With_the_wish_the_correction_gets_the_text_of_the_name_list_and_all_terms()
    {
        _own.Add(new SpeechGlossaryEntry { Id = Guid.NewGuid(), Term = "Hostpoint-Konto", Mishearings = [] });
        _corrector.CorrectAsync("Frag Qwen", German, Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<string?>("Frag Qwen."));

        (await Create().RefineAsync("Frag Quen", German, true, CancellationToken.None)).ShouldBe("Frag Qwen.");

        await _corrector.Received(1).CorrectAsync(
            "Frag Qwen",
            German,
            Arg.Is<IReadOnlyList<string>>(terms => terms[0] == "Hostpoint-Konto" && terms.Contains("Qwen")
                && terms.Count(term => term == "Distill") == 1),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_failure_of_the_correction_step_keeps_the_text_of_the_name_list()
    {
        _corrector.CorrectAsync(default!, default!, default!, default)
            .ReturnsForAnyArgs<Task<string?>>(_ => throw new InvalidOperationException("db"));

        (await Create().RefineAsync("Frag Quen", German, true, CancellationToken.None)).ShouldBe("Frag Qwen");
    }

    [Test]
    public async Task A_failure_of_the_name_list_keeps_the_recognised_text_and_asks_no_model()
    {
        _glossary.ListAsync(default).ReturnsForAnyArgs<Task<IReadOnlyList<SpeechGlossaryEntry>>>(_ => throw new InvalidOperationException("db"));

        (await Create().RefineAsync("Frag Quen", German, true, CancellationToken.None)).ShouldBe("Frag Quen");

        await _corrector.DidNotReceiveWithAnyArgs().CorrectAsync(default!, default!, default!, default);
    }

    [Test]
    public async Task A_correction_that_gives_nothing_keeps_the_text_of_the_name_list()
    {
        (await Create().RefineAsync("Frag Quen", German, true, CancellationToken.None)).ShouldBe("Frag Qwen");
    }

    [Test]
    public async Task An_empty_text_is_returned_as_it_is_without_reading_anything()
    {
        (await Create().RefineAsync(string.Empty, German, true, CancellationToken.None)).ShouldBe(string.Empty);

        await _glossary.DidNotReceiveWithAnyArgs().ListAsync(default);
    }

    private SpeechTranscriptRefiner Create() => new(_glossary, _corrector, NullLogger<SpeechTranscriptRefiner>.Instance);
}
