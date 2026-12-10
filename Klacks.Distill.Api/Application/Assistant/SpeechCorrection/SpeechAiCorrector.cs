// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// The AI correction of a recognised text (stage 3 of the speech input). It asks the owner's default model through the one door of the
/// assistant (<see cref="IAssistantLlmResolver"/>), so the masking of the assistant applies unchanged: the transcript is masked by the
/// session. The names of senders and accounts are read and go along only when nothing is masked (a local model), never to a cloud model; a term of
/// the name list goes along only when the session would not mask it. No usable model, a budget that does not fit (also a budget of 0),
/// usage that cannot be recorded, a failure, an answer that is empty, cut off, only thinking, still holds a token or moved too far
/// from the transcript (<see cref="SpeechCorrectionGuard"/>), and the time limit of
/// <see cref="SpeechCorrectionLimits.ModelTimeLimitSeconds"/> seconds all give null: the caller keeps the text. The tokens of every call
/// that was made are stored, whatever came of it. No turn lock, no history; the log names outcomes and counts only, never text.
/// @param resolver - Gives the default model with its masking session
/// @param names - Reads the sender and account names, only for a local model
/// @param usage - Reads and stores the day's token usage
/// @param settings - The effective daily budget
/// @param breaker - The tally of usage that could not be stored
/// @param clock - Names the installation's day
/// @param timeProvider - Drives the time limit of the model call
/// @param logger - Receives outcomes and counts only
/// </summary>

using System.Text.RegularExpressions;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Domain.Services.Assistant;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;
using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;
using Klacks.Distill.Api.Domain.Services.Speech;

namespace Klacks.Distill.Api.Application.Assistant.SpeechCorrection;

public sealed partial class SpeechAiCorrector(
    IAssistantLlmResolver resolver,
    ISpeechGlossaryNameSource names,
    ILlmUsageRepository usage,
    IDistillSettingsProvider settings,
    UsageRecordingBreaker breaker,
    IDistillClock clock,
    TimeProvider timeProvider,
    ILogger<SpeechAiCorrector> logger) : ISpeechAiCorrector
{
    private const string NoModel = "no model";
    private const string Refused = "budget or usage refused";
    private const string Timeout = "time limit";
    private const string Failed = "failed";
    private const string Rejected = "rejected";
    private const string Corrected = "corrected";
    private const string Unchanged = "unchanged";
    private const string TokenPattern =
        PseudonymTokenShape.BoundaryBefore + "(?:" + PseudonymTokenShape.PrefixAlternation + ")-" + PseudonymTokenShape.DigitsPattern;

    private readonly AssistantUsageMeter _meter = new(usage, settings, breaker, clock, logger);

    public async Task<string?> CorrectAsync(string text, string language, IReadOnlyList<string> terms, CancellationToken cancellationToken)
    {
        var llm = await ResolveAsync(cancellationToken);
        if (llm is null)
        {
            return Ended(NoModel, null);
        }

        IReadOnlyList<string> offered = llm.Session.IsActive
            ? terms
            : [.. terms, .. await names.ListLocalModelNamesAsync(SpeechGlossaryLimits.MaxSenderNames, cancellationToken)];
        var sentTerms = ModelSafeTerms(llm.Session, offered);
        var request = SpeechCorrectionPrompt.Build(llm.ApiModelId, language, llm.Session.PseudonymizeText(text), sentTerms);
        var requestChars = SpeechCorrectionPrompt.CountChars(request);
        if (await _meter.CheckAsync(UsageEstimate.Tokens(requestChars) + SpeechCorrectionLimits.MaxOutputTokens, cancellationToken) is not null)
        {
            return Ended(Refused, null);
        }

        LLMProviderResponse? response = null;
        var timedOut = false;
        try
        {
            (response, timedOut) = await CallAsync(llm, request, cancellationToken);
        }
        finally
        {
            await _meter.RecordCallAsync(response, requestChars);
        }

        if (response is null)
        {
            return Ended(timedOut ? Timeout : Failed, null);
        }

        var accepted = Judge(text, response);
        return accepted is null
            ? Ended(Rejected, null)
            : Ended(string.Equals(accepted, text, StringComparison.Ordinal) ? Unchanged : Corrected, accepted);
    }

    private async Task<AssistantLlm?> ResolveAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await resolver.ResolveAsync(cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("The model of a speech correction could not be resolved: {ExceptionType}", exception.GetType().Name);
            return null;
        }
    }

    private static List<string> ModelSafeTerms(IPseudonymSession session, IReadOnlyList<string> terms)
    {
        var sent = new List<string>();
        var chars = 0;
        foreach (var term in terms
            .Select(term => TextSanitizer.CleanName(term, SpeechGlossaryLimits.MaxTermLength))
            .Where(term => term.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (sent.Count >= SpeechCorrectionLimits.MaxTerms || chars + term.Length > SpeechCorrectionLimits.MaxTermChars)
            {
                break;
            }

            if (!session.ContainsUnmaskedValue(term))
            {
                sent.Add(term);
                chars += term.Length;
            }
        }

        return sent;
    }

    private async Task<(LLMProviderResponse? Response, bool TimedOut)> CallAsync(
        AssistantLlm llm, LLMProviderRequest request, CancellationToken cancellationToken)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(SpeechCorrectionLimits.ModelTimeLimitSeconds), timeProvider);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        try
        {
            return (await llm.Provider.ProcessAsync(request, linked.Token), false);
        }
        catch (OperationCanceledException) when (limit.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            return (null, true);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("The model call of a speech correction failed: {ExceptionType}", exception.GetType().Name);
            return (null, false);
        }
    }

    private static string? Judge(string text, LLMProviderResponse response)
    {
        if (!response.Success || response.ReasoningWithoutContent || response.OutputTruncated || string.IsNullOrWhiteSpace(response.Content))
        {
            return null;
        }

        var corrected = TextSanitizer.CleanName(response.Content, SpeechRules.MaxTextLength);
        if (LeftoverToken().IsMatch(corrected))
        {
            return null;
        }

        return SpeechCorrectionGuard.Accept(text, corrected) ? corrected : null;
    }

    private string? Ended(string outcome, string? corrected)
    {
        var length = corrected?.Length ?? 0;
        logger.LogInformation("A speech correction ended: {Outcome}, {Length} characters", outcome, length);
        return corrected;
    }

    [GeneratedRegex(TokenPattern, RegexOptions.CultureInvariant)]
    private static partial Regex LeftoverToken();
}
