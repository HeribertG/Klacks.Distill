// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// The optional cleanup of a dictated German text by the local cleanup service (OpenWhispr text edit 2B on llama.cpp): fillers,
/// repetitions and self-corrections out, punctuation in. It runs only when a cleanup address is configured and local
/// (<see cref="SpeechServiceOptions.NormalizedCleanupUrl"/>), the speech is German and the text is short enough for the guard
/// (<see cref="SpeechCleanupGuard.CanJudge"/>, so a longer one is never sent); the text goes to that local service unmasked,
/// never to a cloud. Like every other model call of Distill it counts against the daily token budget: the budget is checked before
/// (a budget of 0 or usage that cannot be recorded skips the call); a call that answered or ran into the time limit is charged with the
/// tokens the service reported (an estimate when it reported none), a call that failed without an answer (service stopped, HTTP error)
/// or was cancelled by the caller is not. An answer is taken only when it is not empty, differs from the text and passes
/// <see cref="SpeechCleanupGuard"/> with the terms of the name list. No service, another language, a text too long, the budget, a
/// failure, an unchanged answer, the time limit of <see cref="SpeechCleanupServiceLimits.TimeLimitSeconds"/> seconds and a refusal of the guard all give null: the caller goes
/// on exactly as without the cleanup. Whether a call ran into the time limit goes to <see cref="SpeechCleanupSlownessTally"/>. The log
/// names outcomes, the rule of a refusal and counts only, never text.
/// @param options - The configured cleanup address and model
/// @param client - Talks to the cleanup service
/// @param tally - Remembers the recent time-outs for the hint of the settings
/// @param usage - Reads and stores the day's token usage
/// @param settings - The effective daily budget
/// @param breaker - The tally of usage that could not be stored
/// @param clock - Names the installation's day
/// @param timeProvider - Drives the time limit
/// @param logger - Receives outcomes and counts only
/// </summary>

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Domain.Services.Assistant;
using Klacks.Distill.Api.Domain.Services.Speech;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Application.Assistant.SpeechCorrection;

public sealed class SpeechCleaner(
    IOptions<SpeechServiceOptions> options,
    ILocalCleanupClient client,
    SpeechCleanupSlownessTally tally,
    ILlmUsageRepository usage,
    IDistillSettingsProvider settings,
    UsageRecordingBreaker breaker,
    IDistillClock clock,
    TimeProvider timeProvider,
    ILogger<SpeechCleaner> logger) : ISpeechCleaner
{
    private const string NotConfigured = "no service";
    private const string OtherLanguage = "language";
    private const string Refused = "budget or usage refused";
    private const string Timeout = "time limit";
    private const string Failed = "failed";
    private const string Cleaned = "cleaned";
    private const string Unchanged = "unchanged";
    private const string TooLong = "too long";

    private readonly AssistantUsageMeter _meter = new(usage, settings, breaker, clock, logger);

    public async Task<string?> CleanAsync(string text, string language, IReadOnlyList<string> terms, CancellationToken cancellationToken)
    {
        if (options.Value.NormalizedCleanupUrl is not { } serviceUrl)
        {
            return Ended(NotConfigured, null);
        }

        if (!string.Equals(language, SpeechCleanupServiceLimits.Language, StringComparison.Ordinal))
        {
            return Ended(OtherLanguage, null);
        }

        if (!SpeechCleanupGuard.CanJudge(text))
        {
            return Ended(TooLong, null);
        }

        var request = SpeechCleanupPrompt.Build(options.Value.CleanupModel, text, terms);
        var requestChars = SpeechCleanupPrompt.CountChars(request);
        if (await _meter.CheckAsync(UsageEstimate.Tokens(requestChars) + SpeechCleanupServiceLimits.MaxOutputTokens, cancellationToken) is not null)
        {
            return Ended(Refused, null);
        }

        SpeechCleanupCompletion? completion = null;
        var timedOut = false;
        try
        {
            (completion, timedOut) = await CallAsync(serviceUrl, request, cancellationToken);
        }
        finally
        {
            if (timedOut || completion is { Content: not null } or { InputTokens: > 0 } or { OutputTokens: > 0 })
            {
                await RecordAsync(completion, requestChars);
            }
        }

        tally.Record(timedOut);
        if (completion?.Content is not { } content)
        {
            return Ended(timedOut ? Timeout : Failed, null);
        }

        var cleaned = TextSanitizer.CleanName(content, SpeechRules.MaxTextLength);
        var verdict = SpeechCleanupGuard.Judge(text, cleaned, terms);
        if (!verdict.Accepted)
        {
            logger.LogInformation("A speech cleanup was refused by rule {Rule}", verdict.Rule);
            return null;
        }

        return string.Equals(cleaned, text, StringComparison.Ordinal) ? Ended(Unchanged, null) : Ended(Cleaned, cleaned);
    }

    private async Task<(SpeechCleanupCompletion? Completion, bool TimedOut)> CallAsync(
        string serviceUrl, SpeechCleanupRequest request, CancellationToken cancellationToken)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(SpeechCleanupServiceLimits.TimeLimitSeconds), timeProvider);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        try
        {
            return (await client.CompleteAsync(serviceUrl, request, linked.Token), false);
        }
        catch (OperationCanceledException) when (limit.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            return (null, true);
        }
    }

    private Task RecordAsync(SpeechCleanupCompletion? completion, int requestChars) =>
        completion is { InputTokens: > 0 } or { OutputTokens: > 0 }
            ? _meter.RecordAsync(completion.InputTokens, completion.OutputTokens)
            : _meter.RecordAsync(UsageEstimate.Tokens(requestChars), UsageEstimate.Tokens(completion?.Content?.Length ?? 0));

    private string? Ended(string outcome, string? cleaned)
    {
        logger.LogInformation("A speech cleanup ended: {Outcome}, {Length} characters", outcome, cleaned?.Length ?? 0);
        return cleaned;
    }
}
