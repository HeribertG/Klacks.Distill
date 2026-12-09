// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Runs one assistant turn. An invalid message, another running turn or no usable model refuse it before the stream starts. Then it
/// asks the model at most six times (the last time without skills): budget checked before and usage stored after each round, the
/// answer streamed as it arrives, the skill calls of a round run in order and their masked results sent back framed as data, while the
/// round's assistant message lists the calls made. Every raw input is masked once by the turn's session and the model's text is
/// restored on the way back. A failure is an error event with a code; a cancellation by the caller sends and stores nothing; only an
/// answered turn is stored (the owner's message and the shown answer, in plain text). Logs carry counts, names and codes only.
/// What happens with actions (confirmation before the model, cancel, cards, the stop at a proposal) is in AssistantTurnActionSteps.
/// A navigation the skill asked for is sent as one navigate event after the skill calls of its round.
/// A setup-help turn (the free AI steps in where a setup playbook ends) confirms no action, needs a pending fallback of the run
/// (else it is refused as invalid before the stream starts), runs with read and navigation skills only and carries Distill's brief
/// in the volatile prompt of every round; the brief is never stored. The model is resolved first, so without a model the fallback
/// stays pending and nothing is counted. An open action card is dropped only when the turn really starts: a turn refused before
/// the stream (no model, nothing to take) leaves it open.
/// @param resolver - Gives the default model with its masking session
/// @param history - The stored thread
/// @param catalogue - The skills offered to the model
/// @param gate - Lets one turn run at a time
/// @param settings - The effective daily budget
/// @param usage - Reads and stores the day's token usage
/// @param breaker - The tally of usage that could not be stored
/// @param clock - Names today and now
/// @param timeProvider - Drives the turn time limit and the retry backoff
/// @param logger - Receives names, counts and codes only
/// @param actions - The action steps of the turn
/// @param navigation - The navigation the skills asked for in the turn
/// @param setupHelp - Reads the run of the setup playbook for the turn: the brief of a setup-help turn, the count of a question
/// @param setupState - The setup line of a normal turn (where the setup stands while it is incomplete), carried in the volatile prompt
///   of every round like the brief, never stored; a setup-help turn carries its brief instead; a failed read only leaves it out
/// </summary>

using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Application.Assistant.Actions;
using Klacks.Distill.Api.Application.Assistant.Navigation;
using Klacks.Distill.Api.Application.Assistant.Skills;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Application.SetupPlaybooks;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Models.Assistant;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Domain.Services.Assistant;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;
using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;

namespace Klacks.Distill.Api.Application.Assistant;

public sealed class AssistantTurnService(
    IAssistantLlmResolver resolver,
    IAssistantHistoryRepository history,
    AssistantSkillCatalogue catalogue,
    AssistantTurnGate gate,
    IDistillSettingsProvider settings,
    ILlmUsageRepository usage,
    UsageRecordingBreaker breaker,
    IDistillClock clock,
    TimeProvider timeProvider,
    ILogger<AssistantTurnService> logger,
    AssistantTurnActionSteps actions,
    AssistantNavigationTurnState navigation,
    SetupHelpTurns setupHelp,
    IAssistantSetupStateReader setupState) : IAssistantTurnService
{
    private readonly AssistantUsageMeter _meter = new(usage, settings, breaker, clock, logger);
    private readonly AssistantToolRunner _tools = new(catalogue, logger, () => actions.ProposalMade);

    public async Task<AssistantErrorCode?> RunAsync(AssistantTurnRequest request, IAssistantEventSink sink, CancellationToken cancellationToken)
    {
        var message = request.Message;
        if (string.IsNullOrWhiteSpace(message) || message.Length > AssistantDefaults.MaxMessageChars
            || message.Contains(AssistantDefaults.NulCharacter))
        {
            return AssistantErrorCode.InvalidRequest;
        }

        if (!gate.TryEnter())
        {
            return AssistantErrorCode.TurnRunning;
        }

        try
        {
            actions.Begin();
            navigation.Reset();
            if (!request.SetupHelp && await actions.TryConfirmAsync(request, cancellationToken) is { } confirmed)
            {
                await sink.BeginAsync(cancellationToken);
                await RunConfirmationAsync(message, request.Language, confirmed, sink, cancellationToken);
                return null;
            }

            AssistantLlm? llm;
            try
            {
                llm = await resolver.ResolveAsync(cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError("The model of an assistant turn could not be resolved: {ExceptionType}", exception.GetType().Name);
                return AssistantErrorCode.Internal;
            }

            if (llm is null)
            {
                return AssistantErrorCode.NoModel;
            }

            var help = await setupHelp.PrepareAsync(request.SetupHelp, cancellationToken);
            if (help.Refused)
            {
                return AssistantErrorCode.InvalidRequest;
            }

            if (help.Brief is not null)
            {
                catalogue.RestrictToReadAndNavigation();
            }

            var cancelled = actions.CancelOpen();
            await sink.BeginAsync(cancellationToken);
            await RunStartedAsync(message, request.Language, cancelled, llm, help.Brief, sink, cancellationToken);
            return null;
        }
        finally
        {
            gate.Exit();
        }
    }

    private async Task RunConfirmationAsync(
        string message, string? language, AssistantActionExecution confirmed, IAssistantEventSink sink, CancellationToken cancellationToken)
    {
        await sink.WriteAsync(AssistantStreamEvent.Start(), cancellationToken);
        await sink.WriteAsync(AssistantStreamEvent.ActionResult(confirmed), cancellationToken);
        var line = AssistantTurnActionSteps.ConfirmationLine(confirmed.Result.Outcome, language);
        var stored = await StoreAsync(message, TurnOutcome.Answered(line, 0, 0));
        logger.LogInformation("An assistant turn confirmed an action: {Outcome}", confirmed.Result.Outcome);
        await EmitLastAsync(
            stored.Code is { } code ? AssistantStreamEvent.Error(code) : AssistantStreamEvent.Done(0), sink, cancellationToken);
    }

    private async Task RunStartedAsync(
        string message, string? language, Guid? cancelled, AssistantLlm llm, string? turnContext, IAssistantEventSink sink,
        CancellationToken cancellationToken)
    {
        Task Emit(AssistantStreamEvent streamEvent) => sink.WriteAsync(streamEvent, cancellationToken);

        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(AssistantDefaults.TurnTimeLimitSeconds), timeProvider);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        TurnOutcome outcome;
        try
        {
            await Emit(AssistantStreamEvent.Start());
            if (cancelled is { } cancelledId)
            {
                await Emit(AssistantStreamEvent.ActionCancelled(cancelledId));
            }

            outcome = await RunRoundsAsync(message, language, llm, turnContext, Emit, linked.Token);
        }
        catch (OperationCanceledException) when (limit.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            outcome = TurnOutcome.Failed(AssistantErrorCode.ProviderFailed);
        }
        catch (Exception exception) when (cancellationToken.IsCancellationRequested)
        {
            logger.LogInformation("An assistant turn was cancelled ({ExceptionType})", exception.GetType().Name);
            actions.Abandon();
            cancellationToken.ThrowIfCancellationRequested();
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError("An assistant turn failed: {ExceptionType}", exception.GetType().Name);
            outcome = TurnOutcome.Failed(AssistantErrorCode.Internal);
        }

        if (outcome.Code is null)
        {
            outcome = await StoreAsync(message, outcome);
        }

        if (actions.Finish(outcome.Code is null) is { } proposed)
        {
            await EmitLastAsync(proposed, sink, cancellationToken);
        }

        logger.LogInformation(
            "An assistant turn ended: {Outcome}, {Rounds} round(s), {SkillsUsed} successful skill call(s)",
            outcome.Code?.ToString() ?? AssistantSseEvents.Done, outcome.Rounds, outcome.SkillsUsed);
        await EmitLastAsync(
            outcome.Code is { } code ? AssistantStreamEvent.Error(code) : AssistantStreamEvent.Done(outcome.SkillsUsed), sink, cancellationToken);
    }

    private async Task<string?> SetupLineAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await setupState.ReadLineAsync(cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("The setup line of an assistant turn could not be read: {ExceptionType}", exception.GetType().Name);
            return null;
        }
    }

    private async Task<TurnOutcome> RunRoundsAsync(
        string message, string? language, AssistantLlm llm, string? turnContext, Func<AssistantStreamEvent, Task> emit,
        CancellationToken cancellationToken)
    {
        var session = llm.Session;
        turnContext ??= await SetupLineAsync(cancellationToken);
        var running = await LoadHistoryAsync(session, cancellationToken);
        var current = session.PseudonymizeText(RawText(message));
        var functionChars = JsonSerializer.Serialize(catalogue.Functions).Length;
        var shown = new StringBuilder();
        var skillsUsed = 0;

        for (var round = 1; round <= AssistantDefaults.MaxRounds; round++)
        {
            var offerTools = round < AssistantDefaults.MaxRounds;
            LLMUsage? reported = null;
            var request = AssistantPromptBuilder.Build(
                llm.ApiModelId, clock.Today, running, current, offerTools ? catalogue.Functions : [], reportedUsage => reported = reportedUsage,
                turnContext);
            var requestChars = AssistantPromptBuilder.CountChars(request, offerTools ? functionChars : 0);
            var refusal = await _meter.CheckAsync(UsageEstimate.Tokens(requestChars) + AssistantDefaults.MaxOutputTokens, cancellationToken);
            if (refusal is not null)
            {
                return TurnOutcome.Failed(refusal.Value, round - 1);
            }

            var reader = new ProviderStreamReader(logger, timeProvider);
            var roundHasContent = false;
            try
            {
                await foreach (var received in reader.ReadAsync(llm.Provider, request, llm.ApiModelId, cancellationToken))
                {
                    var chunk = WithoutNul(received);
                    if (chunk.Length == 0)
                    {
                        continue;
                    }

                    if (!roundHasContent && shown.Length > 0)
                    {
                        shown.Append(AssistantSystemPrompt.RoundSeparator);
                        await emit(AssistantStreamEvent.Content(AssistantSystemPrompt.RoundSeparator));
                    }

                    roundHasContent = true;
                    shown.Append(chunk);
                    await emit(AssistantStreamEvent.Content(chunk));
                }

                reader.Accumulator.FinalizeFunctionCalls();
            }
            finally
            {
                if (reader.Cause is not PseudonymRefusedException)
                {
                    await RecordUsageAsync(reported, requestChars, reader.Accumulator);
                }
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (reader.Failed)
            {
                return TurnOutcome.Failed(MapFailure(reader.Cause), round);
            }

            var calls = reader.Accumulator.FunctionCalls.ToList();
            if (calls.Count == 0 || !offerTools)
            {
                return string.IsNullOrWhiteSpace(shown.ToString())
                    ? TurnOutcome.Failed(calls.Count == 0 ? AssistantErrorCode.ProviderFailed : AssistantErrorCode.TooManyRounds, round)
                    : TurnOutcome.Answered(shown.ToString(), round, skillsUsed);
            }

            var ran = await _tools.RunAsync(calls, session, emit, cancellationToken);
            skillsUsed += ran.SkillsSucceeded;
            foreach (var executed in actions.TakeExecutedEvents())
            {
                await emit(executed);
            }

            if (navigation.TakePending() is { } requested)
            {
                await emit(AssistantStreamEvent.Navigate(requested));
            }

            if (actions.ProposalMade)
            {
                return TurnOutcome.Answered(actions.WithCardLine(shown.ToString(), language), round, skillsUsed);
            }

            running.Add(new LLMMessage { Role = AssistantMessageRoles.User, Content = current });
            running.Add(new LLMMessage
            {
                Role = AssistantMessageRoles.Assistant,
                Content = RoundContent(WithoutNul(reader.Accumulator.AccumulatedContent), ran.Listed, session),
            });
            current = ToolResultFormatter.Format(ran.Entries, AssistantDefaults.MaxToolResultChars, AssistantDefaults.MaxToolResultCharsPerRound);
        }

        return TurnOutcome.Failed(AssistantErrorCode.TooManyRounds, AssistantDefaults.MaxRounds);
    }

    private async Task<List<LLMMessage>> LoadHistoryAsync(IPseudonymSession session, CancellationToken cancellationToken)
    {
        var stored = await history.ListAsync(AssistantDefaults.MaxHistoryMessages, cancellationToken);
        var messages = new List<LLMMessage>(stored.Count);
        foreach (var entry in stored)
        {
            if (messages.Count == 0 && entry.Role == AssistantRole.Assistant)
            {
                continue;
            }

            messages.Add(new LLMMessage
            {
                Role = entry.Role == AssistantRole.User ? AssistantMessageRoles.User : AssistantMessageRoles.Assistant,
                Content = session.PseudonymizeText(RawText(entry.Content)),
            });
        }

        return messages;
    }

    private static string WithoutNul(string text) =>
        text.Contains(AssistantDefaults.NulCharacter) ? text.Replace(AssistantDefaults.NulCharacter.ToString(), string.Empty) : text;

    private static string RawText(string text) => ToolResultSanitizer.EscapeDelimiters(PromptFields.Neutralise(text));

    private static string RoundContent(string restored, IReadOnlyList<ToolResultEntry> entries, IPseudonymSession session)
    {
        var calls = AssistantSystemPrompt.CallListPrefix
            + string.Join(
                AssistantSystemPrompt.CallListSeparator,
                entries.Select(entry => ToolResultSanitizer.EscapeDelimiters(entry.Name + entry.ArgumentSummary)))
            + AssistantSystemPrompt.CallListSuffix;
        return string.IsNullOrWhiteSpace(restored)
            ? calls
            : session.PseudonymizeRestored(RawText(restored)) + AssistantSystemPrompt.RoundSeparator + calls;
    }

    private async Task RecordUsageAsync(LLMUsage? reported, int requestChars, StreamAccumulator accumulator)
    {
        if (reported is { TotalTokens: > 0 })
        {
            await _meter.RecordAsync(
                TokenCount.Sum(reported.InputTokens, reported.CacheCreationInputTokens, reported.CacheReadInputTokens),
                TokenCount.Sum(reported.OutputTokens));
            return;
        }

        var outputChars = accumulator.AccumulatedContent.Length
            + accumulator.FunctionCalls.Sum(call => call.FunctionName.Length + JsonSerializer.Serialize(call.Parameters).Length);
        await _meter.RecordAsync(UsageEstimate.Tokens(requestChars), UsageEstimate.Tokens(outputChars));
    }

    private async Task<TurnOutcome> StoreAsync(string message, TurnOutcome answered)
    {
        var answer = answered.Answer!;
        try
        {
            var userAt = clock.UtcNow;
            var answerAt = clock.UtcNow;
            var earliest = userAt.AddMilliseconds(1);
            if (answerAt < earliest)
            {
                answerAt = earliest;
            }

            await history.AddAsync(
                [
                    new AssistantMessage { Id = Guid.NewGuid(), Role = AssistantRole.User, Content = message, CreatedUtc = userAt },
                    new AssistantMessage { Id = Guid.NewGuid(), Role = AssistantRole.Assistant, Content = Cut(answer), CreatedUtc = answerAt },
                ],
                CancellationToken.None);
            return answered;
        }
        catch (Exception exception)
        {
            logger.LogError("The assistant thread could not be stored: {ExceptionType}", exception.GetType().Name);
            return TurnOutcome.Failed(AssistantErrorCode.Internal, answered.Rounds);
        }
    }

    private async Task EmitLastAsync(AssistantStreamEvent streamEvent, IAssistantEventSink sink, CancellationToken cancellationToken)
    {
        try
        {
            await sink.WriteAsync(streamEvent, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("The last event of an assistant turn could not be written: {ExceptionType}", exception.GetType().Name);
        }
    }

    private sealed class TurnOutcome
    {
        private TurnOutcome(AssistantErrorCode? code, string? answer, int rounds, int skillsUsed)
        {
            Code = code;
            Answer = answer;
            Rounds = rounds;
            SkillsUsed = skillsUsed;
        }

        internal AssistantErrorCode? Code { get; }

        internal string? Answer { get; }

        internal int Rounds { get; }

        internal int SkillsUsed { get; }

        internal static TurnOutcome Answered(string answer, int rounds, int skillsUsed) => new(null, answer, rounds, skillsUsed);

        internal static TurnOutcome Failed(AssistantErrorCode code, int rounds = 0) => new(code, null, rounds, 0);
    }

    private static AssistantErrorCode MapFailure(Exception? cause) => cause switch
    {
        PseudonymRefusedException => AssistantErrorCode.PseudonymRefused,
        ITransientProviderFailure { IsTransient: true } => AssistantErrorCode.ProviderRateLimited,
        _ => AssistantErrorCode.ProviderFailed,
    };

    private static string Cut(string answer)
    {
        if (answer.Length <= AssistantDefaults.MaxStoredChars)
        {
            return answer;
        }

        var length = char.IsHighSurrogate(answer[AssistantDefaults.MaxStoredChars - 1])
            ? AssistantDefaults.MaxStoredChars - 1
            : AssistantDefaults.MaxStoredChars;
        return answer[..length];
    }
}
