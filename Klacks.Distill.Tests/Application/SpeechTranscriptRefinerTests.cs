// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Models;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The refiner always applies the name list (the owner's entries before the built-in ones), asks for the local cleanup and the AI
/// correction only when each is asked for; both get the terms of the list. A cleanup that gives a text is the result (with the text
/// before it when it changed) and the correction is not asked on top; a cleanup that gives nothing or fails leaves everything exactly
/// as without it. A correction that gives nothing or fails keeps the text of the name list.
/// </summary>
[TestFixture]
public class SpeechTranscriptRefinerTests
{
    private const string German = "de";

    private ISpeechGlossaryRepository _glossary = null!;
    private ISpeechAiCorrector _corrector = null!;
    private ISpeechCleaner _cleaner = null!;
    private List<SpeechGlossaryEntry> _own = null!;

    [SetUp]
    public void SetUp()
    {
        _own = [];
        _glossary = Substitute.For<ISpeechGlossaryRepository>();
        _glossary.ListAsync(Arg.Any<CancellationToken>()).Returns(_ => Task.FromResult<IReadOnlyList<SpeechGlossaryEntry>>(_own));
        _corrector = Substitute.For<ISpeechAiCorrector>();
        _corrector.CorrectAsync(default!, default!, default!, default).ReturnsForAnyArgs(Task.FromResult<string?>(null));
        _cleaner = Substitute.For<ISpeechCleaner>();
        _cleaner.CleanAsync(default!, default!, default!, default).ReturnsForAnyArgs(Task.FromResult<string?>(null));
    }

    [Test]
    public async Task Without_the_wish_of_the_caller_only_the_name_list_applies_and_no_model_is_asked()
    {
        (await Create().RefineAsync("Was kann Distel", German, false, false, CancellationToken.None)).Text.ShouldBe("Was kann Distill");

        await _corrector.DidNotReceiveWithAnyArgs().CorrectAsync(default!, default!, default!, default);
    }

    [Test]
    public async Task An_owner_entry_rewrites_its_mishearing_before_the_built_in_one()
    {
        _own.Add(new SpeechGlossaryEntry { Id = Guid.NewGuid(), Term = "Dieter Distel", Mishearings = ["Distel"] });

        (await Create().RefineAsync("Was kann Distel", German, false, false, CancellationToken.None)).Text.ShouldBe("Was kann Dieter Distel");
    }

    [Test]
    public async Task With_the_wish_the_correction_gets_the_text_of_the_name_list_and_all_terms()
    {
        _own.Add(new SpeechGlossaryEntry { Id = Guid.NewGuid(), Term = "Hostpoint-Konto", Mishearings = [] });
        _corrector.CorrectAsync("Frag Qwen", German, Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<string?>("Frag Qwen."));

        (await Create().RefineAsync("Frag Quen", German, true, false, CancellationToken.None)).Text.ShouldBe("Frag Qwen.");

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

        (await Create().RefineAsync("Frag Quen", German, true, false, CancellationToken.None)).Text.ShouldBe("Frag Qwen");
    }

    [Test]
    public async Task A_failure_of_the_name_list_keeps_the_recognised_text_and_asks_no_model()
    {
        _glossary.ListAsync(default).ReturnsForAnyArgs<Task<IReadOnlyList<SpeechGlossaryEntry>>>(_ => throw new InvalidOperationException("db"));

        (await Create().RefineAsync("Frag Quen", German, true, false, CancellationToken.None)).Text.ShouldBe("Frag Quen");

        await _corrector.DidNotReceiveWithAnyArgs().CorrectAsync(default!, default!, default!, default);
    }

    [Test]
    public async Task A_correction_that_gives_nothing_keeps_the_text_of_the_name_list()
    {
        (await Create().RefineAsync("Frag Quen", German, true, false, CancellationToken.None)).Text.ShouldBe("Frag Qwen");
    }

    [Test]
    public async Task An_empty_text_is_returned_as_it_is_without_reading_anything()
    {
        (await Create().RefineAsync(string.Empty, German, true, false, CancellationToken.None)).Text.ShouldBe(string.Empty);

        await _glossary.DidNotReceiveWithAnyArgs().ListAsync(default);
    }

    [Test]
    public async Task An_accepted_cleanup_is_the_result_with_the_text_before_it_and_the_correction_is_not_asked()
    {
        _cleaner.CleanAsync("ähm frag Qwen", German, Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<string?>("Frag Qwen."));

        var refined = await Create().RefineAsync("ähm frag Quen", German, true, true, CancellationToken.None);

        refined.ShouldBe(new RefinedTranscript("Frag Qwen.", "ähm frag Qwen"));
        await _cleaner.Received(1).CleanAsync(
            "ähm frag Qwen", German, Arg.Is<IReadOnlyList<string>>(terms => terms.Contains("Qwen")), Arg.Any<CancellationToken>());
        await _corrector.DidNotReceiveWithAnyArgs().CorrectAsync(default!, default!, default!, default);
    }

    [Test]
    public async Task A_cleanup_that_changes_nothing_gives_no_text_before_it()
    {
        _cleaner.CleanAsync(default!, default!, default!, default).ReturnsForAnyArgs(Task.FromResult<string?>("Frag Qwen"));

        (await Create().RefineAsync("Frag Quen", German, false, true, CancellationToken.None)).ShouldBe(new RefinedTranscript("Frag Qwen", null));
    }

    [Test]
    public async Task A_cleanup_that_gives_nothing_leaves_the_correction_exactly_as_without_it()
    {
        _corrector.CorrectAsync("Frag Qwen", German, Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<string?>("Frag Qwen."));

        (await Create().RefineAsync("Frag Quen", German, true, true, CancellationToken.None)).ShouldBe(new RefinedTranscript("Frag Qwen.", null));

        await _cleaner.ReceivedWithAnyArgs(1).CleanAsync(default!, default!, default!, default);
    }

    [Test]
    public async Task A_failing_cleanup_keeps_the_text_of_the_name_list_when_the_correction_is_off()
    {
        _cleaner.CleanAsync(default!, default!, default!, default).ReturnsForAnyArgs<Task<string?>>(_ => throw new HttpRequestException("down"));

        (await Create().RefineAsync("Frag Quen", German, false, true, CancellationToken.None)).ShouldBe(new RefinedTranscript("Frag Qwen", null));

        await _corrector.DidNotReceiveWithAnyArgs().CorrectAsync(default!, default!, default!, default);
    }

    [Test]
    public async Task Without_the_wish_for_the_cleanup_the_cleaner_is_never_asked()
    {
        await Create().RefineAsync("Frag Quen", German, true, false, CancellationToken.None);

        await _cleaner.DidNotReceiveWithAnyArgs().CleanAsync(default!, default!, default!, default);
    }

    private SpeechTranscriptRefiner Create() => new(_glossary, _cleaner, _corrector, NullLogger<SpeechTranscriptRefiner>.Instance);
}
