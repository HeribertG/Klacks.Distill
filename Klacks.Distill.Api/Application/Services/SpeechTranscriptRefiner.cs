// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services.Speech;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Improves a recognised text in up to three steps. First the name list, always and at no cost: the owner's entries (they win over a
/// built-in mishearing) and the built-in names of <see cref="SpeechGlossaryBuiltIns"/> rewrite known mishearings as whole words
/// (<see cref="SpeechGlossaryApplier"/>). Then, only when the caller asks for it (the handler does so for the assistant bar while the
/// owner's switch of the cleanup is on), the local cleanup (<see cref="ISpeechCleaner"/>): when it gives a text, that text is the
/// result, the text before it goes along when the two differ, and the AI correction does not run on top. When the cleanup is not asked
/// for or gives nothing, the AI correction runs exactly as without the cleanup, when it is asked for (the owner's switch of the
/// correction), with the terms of the name list (the corrector adds the sender and account names for a local model only); when it gives
/// nothing or fails in any way, the text of the first step stays. When the name list itself fails (its table cannot be read), the
/// recognised text stays as it is. Names taken from senders never rewrite text without the model.
/// </summary>
/// <param name="glossary">Reads the owner's entries</param>
/// <param name="cleaner">Asks the local cleanup service</param>
/// <param name="corrector">Asks the default model for the correction</param>
/// <param name="logger">Receives the type of an exception of a step, never text</param>
public sealed class SpeechTranscriptRefiner(
    ISpeechGlossaryRepository glossary,
    ISpeechCleaner cleaner,
    ISpeechAiCorrector corrector,
    ILogger<SpeechTranscriptRefiner> logger) : ISpeechTranscriptRefiner
{
    public async Task<RefinedTranscript> RefineAsync(string text, string language, bool correct, bool cleanup, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return new RefinedTranscript(text, null);
        }

        IReadOnlyList<SpeechGlossaryEntry> own;
        string named;
        try
        {
            own = await glossary.ListAsync(cancellationToken);
            var rules = own.Select(entry => new SpeechGlossaryRule(entry.Term, entry.Mishearings)).Concat(SpeechGlossaryBuiltIns.All);
            named = SpeechGlossaryApplier.Apply(text, language, rules);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("The name list of a recognised text failed: {ExceptionType}", exception.GetType().Name);
            return new RefinedTranscript(text, null);
        }

        if (!correct && !cleanup)
        {
            return new RefinedTranscript(named, null);
        }

        var terms = own.Select(entry => entry.Term)
            .Concat(SpeechGlossaryBuiltIns.All.Select(rule => rule.Term))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (cleanup && await CleanAsync(named, language, terms, cancellationToken) is { } cleaned)
        {
            return new RefinedTranscript(cleaned, string.Equals(cleaned, named, StringComparison.Ordinal) ? null : named);
        }

        return new RefinedTranscript(correct ? await CorrectAsync(named, language, terms, cancellationToken) : named, null);
    }

    private async Task<string?> CleanAsync(string named, string language, List<string> terms, CancellationToken cancellationToken)
    {
        try
        {
            return await cleaner.CleanAsync(named, language, terms, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("The cleanup of a recognised text failed: {ExceptionType}", exception.GetType().Name);
            return null;
        }
    }

    private async Task<string> CorrectAsync(string named, string language, List<string> terms, CancellationToken cancellationToken)
    {
        try
        {
            return await corrector.CorrectAsync(named, language, terms, cancellationToken) ?? named;
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("The AI correction of a recognised text failed: {ExceptionType}", exception.GetType().Name);
            return named;
        }
    }
}
