// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Composes the start greeting. The owner's setting decides first: Off gives nothing. The first greeting of the installation day is
/// full, every further one short (a template without facts and without a model). A full greeting counts its facts, and then, unless
/// the owner chose the template, asks the default model once, with its own small request (only language, day part, numbers and two
/// yes/no hints) and a time limit; the budget is checked before and the tokens of every call that was made are stored after,
/// whatever came of it, like for a turn. The answer must pass the validator; every other outcome (no model, budget, limit of calls,
/// time limit, failure, rejection) is a template with its reason and keeps the claim of the day's full greeting, because a greeting
/// was shown. A fresh installation that still lacks a first setup step (no default model ever chosen, or no source) and has nothing to
/// report gets the welcome instead: always the fixed template with that step, never the model (there may be none, and a welcome has no
/// numbers to word). A greeting with something to report is never replaced by the welcome. The reminder of the channel setup guide
/// (<c>ContinueChannelSetup</c>) is not a welcome: it is kept also when there is something to report, the model may still word the
/// greeting, and the UI shows the reminder as a line of its own (it is never part of the model's request, which reads no first step). When the facts or the model path throw, or the client cancels, the claim is given back and the exception goes on, so
/// the next request can still get the full greeting. The greeting is not part of the history, takes no turn lock and logs only kind,
/// source, reason and counts.
/// @param resolver - Gives the default model with its masking session
/// @param facts - Counts the facts of a full greeting
/// @param firstSteps - Tells which first setup step a fresh installation still lacks
/// @param ledger - Gives the full greeting once per day and counts the model calls of the day
/// @param settings - The effective start greeting mode and daily budget
/// @param usage - Reads and stores the day's token usage
/// @param breaker - The tally of usage that could not be stored
/// @param clock - Names the installation's day, its day part and now
/// @param timeProvider - Drives the time limit of the model call
/// @param logger - Receives names, counts and codes only
/// </summary>

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Domain.Services.Assistant;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;

namespace Klacks.Distill.Api.Application.Assistant.Greeting;

public sealed class StartGreetingService(
    IAssistantLlmResolver resolver,
    StartGreetingFactsReader facts,
    IStartGreetingFirstStepReader firstSteps,
    StartGreetingDayLedger ledger,
    IDistillSettingsProvider settings,
    ILlmUsageRepository usage,
    UsageRecordingBreaker breaker,
    IDistillClock clock,
    TimeProvider timeProvider,
    ILogger<StartGreetingService> logger) : IStartGreetingService
{
    private readonly AssistantUsageMeter _meter = new(usage, settings, breaker, clock, logger);

    public async Task<StartGreetingResult?> ComposeAsync(string language, DateTimeOffset? sinceUtc, CancellationToken cancellationToken)
    {
        var mode = (await settings.GetAsync(cancellationToken)).StartGreeting;
        if (mode == StartGreetingMode.Off)
        {
            return null;
        }

        var day = clock.Today;
        var daypart = DaypartOf(clock.LocalNow.Hour);
        if (!ledger.TryClaimFull(day))
        {
            return Ended(new StartGreetingResult(
                StartGreetingKind.Short, StartGreetingSource.Template, null, daypart, StartGreetingFacts.None, null, StartGreetingTokens.None, day));
        }

        try
        {
            var read = await facts.ReadAsync(StartGreetingSince.Resolve(sinceUtc, clock.UtcNow), cancellationToken);
            var step = await firstSteps.ReadAsync(cancellationToken);
            var firstStep = step == StartGreetingFirstStep.ContinueChannelSetup || HasNothingToReport(read) ? step : StartGreetingFirstStep.None;
            var counted = read with { FirstStep = firstStep };
            var template = new StartGreetingResult(
                StartGreetingKind.Full, StartGreetingSource.Template, null, daypart, counted, null, StartGreetingTokens.None, day);
            var askModel = mode == StartGreetingMode.Model
                && firstStep is StartGreetingFirstStep.None or StartGreetingFirstStep.ContinueChannelSetup;
            return Ended(askModel ? await AskModelAsync(language, template, cancellationToken) : template);
        }
        catch
        {
            ledger.ReleaseFull(day);
            throw;
        }
    }

    private async Task<StartGreetingResult> AskModelAsync(string language, StartGreetingResult template, CancellationToken cancellationToken)
    {
        var (llm, unavailable) = await ResolveModelAsync(cancellationToken);
        if (llm is null)
        {
            return template with { FallbackReason = unavailable };
        }

        var request = StartGreetingPrompt.Build(llm.ApiModelId, language, template.Daypart, template.Facts);
        var requestChars = StartGreetingPrompt.CountChars(request);
        var refused = await RefusalBeforeCallAsync(template.Day, requestChars, cancellationToken);
        if (refused is { } reason)
        {
            return template with { FallbackReason = reason };
        }

        var (response, failure) = await CallModelAsync(llm, request, requestChars, cancellationToken);
        var answered = template with { Tokens = await ChargeAsync(response, requestChars) };
        return Judge(answered, response, failure);
    }

    private async Task<(AssistantLlm? Llm, StartGreetingFallbackReason Unavailable)> ResolveModelAsync(CancellationToken cancellationToken)
    {
        try
        {
            var llm = await resolver.ResolveAsync(cancellationToken);
            return (llm, StartGreetingFallbackReason.NoModel);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("The model of a start greeting could not be resolved: {ExceptionType}", exception.GetType().Name);
            return (null, StartGreetingFallbackReason.Failed);
        }
    }

    private async Task<StartGreetingFallbackReason?> RefusalBeforeCallAsync(DateOnly day, int requestChars, CancellationToken cancellationToken)
    {
        var refusal = await _meter.CheckAsync(UsageEstimate.Tokens(requestChars) + StartGreetingDefaults.MaxOutputTokens, cancellationToken);
        if (refusal is not null)
        {
            return refusal == AssistantErrorCode.BudgetUsedUp ? StartGreetingFallbackReason.BudgetUsedUp : StartGreetingFallbackReason.Failed;
        }

        return ledger.TryReserveModelCall(day) ? null : StartGreetingFallbackReason.DayLimit;
    }

    private async Task<(LLMProviderResponse? Response, StartGreetingFallbackReason Failure)> CallModelAsync(
        AssistantLlm llm, LLMProviderRequest request, int requestChars, CancellationToken cancellationToken)
    {
        try
        {
            return await CallWithTimeLimitAsync(llm, request, cancellationToken);
        }
        catch
        {
            await ChargeAsync(null, requestChars);
            throw;
        }
    }

    private async Task<(LLMProviderResponse? Response, StartGreetingFallbackReason Failure)> CallWithTimeLimitAsync(
        AssistantLlm llm, LLMProviderRequest request, CancellationToken cancellationToken)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(StartGreetingDefaults.ModelTimeLimitSeconds), timeProvider);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        try
        {
            return (await llm.Provider.ProcessAsync(request, linked.Token), StartGreetingFallbackReason.Failed);
        }
        catch (OperationCanceledException) when (limit.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            return (null, StartGreetingFallbackReason.Timeout);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("The model call of a start greeting failed: {ExceptionType}", exception.GetType().Name);
            return (null, StartGreetingFallbackReason.Failed);
        }
    }

    private static StartGreetingResult Judge(StartGreetingResult answered, LLMProviderResponse? response, StartGreetingFallbackReason failure)
    {
        if (response is null)
        {
            return answered with { FallbackReason = failure };
        }

        if (!response.Success || response.ReasoningWithoutContent || string.IsNullOrWhiteSpace(response.Content))
        {
            return answered with { FallbackReason = StartGreetingFallbackReason.Failed };
        }

        var accepted = response.OutputTruncated
            ? null
            : StartGreetingValidator.Accept(response.Content, StartGreetingPrompt.SentNumbers(answered.Facts));
        return accepted is null
            ? answered with { FallbackReason = StartGreetingFallbackReason.Rejected }
            : answered with { Source = StartGreetingSource.Model, Text = accepted };
    }

    private async Task<StartGreetingTokens> ChargeAsync(LLMProviderResponse? response, int requestChars)
    {
        int input;
        int output;
        if (response is { Usage.TotalTokens: > 0 } reported)
        {
            var usageOfCall = reported.Usage;
            input = TokenCount.Sum(usageOfCall.InputTokens, usageOfCall.CacheCreationInputTokens, usageOfCall.CacheReadInputTokens);
            output = TokenCount.Sum(usageOfCall.OutputTokens, reported.ReasoningTokens);
        }
        else
        {
            input = UsageEstimate.Tokens(requestChars);
            output = UsageEstimate.Tokens(response?.Content.Length ?? 0);
        }

        await _meter.RecordAsync(input, output);
        return new StartGreetingTokens(input, output);
    }

    private StartGreetingResult Ended(StartGreetingResult result)
    {
        var kind = result.Kind;
        var source = result.Source;
        var why = result.FallbackReason?.ToString() ?? string.Empty;
        var length = result.Text?.Length ?? 0;
        var charged = result.Tokens.Input + result.Tokens.Output;
        logger.LogInformation(
            "A start greeting was composed: {Kind}, {Source}, {Reason}, {Length} characters, {Charged} tokens",
            kind, source, why, length, charged);
        return result;
    }

    private static bool HasNothingToReport(StartGreetingFacts read) =>
        read with { FirstStep = StartGreetingFirstStep.None } == StartGreetingFacts.None;

    private static StartGreetingDaypart DaypartOf(int hour) =>
        hour < StartGreetingDefaults.MorningEndsAtHour
            ? StartGreetingDaypart.Morning
            : hour < StartGreetingDefaults.AfternoonEndsAtHour ? StartGreetingDaypart.Afternoon : StartGreetingDaypart.Evening;
}
