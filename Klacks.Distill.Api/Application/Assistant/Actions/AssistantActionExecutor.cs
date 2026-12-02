// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Models.Assistant;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Assistant.Actions;

/// <summary>
/// The only writer of the assistant's actions. Execute checks the value against the domain of its kind and the notes against what the
/// assistant may see (all of them, or nothing happens: TargetGone), reads the current value, sends the narrow command only where
/// something changes (a note whose fact is already as wanted is left alone and not logged, so its undo never touches it), and writes
/// one audit entry. Undo runs the inverse of an entry while the entry exists and the value is still the one it set (otherwise
/// ChangedMeanwhile and nothing is written), and stores its own entry. Executions and undos of the process run one at a time. A
/// failing command gives Failed; logs carry kind, origin, outcome, count and duration, never a value or a note.
/// </summary>
/// <param name="mediator">Sends the narrow commands</param>
/// <param name="notes">Tells which notes the assistant may see</param>
/// <param name="facts">Reads which notes have a fact set</param>
/// <param name="current">Reads the current value of a setting</param>
/// <param name="audit">Stores the audit entries</param>
/// <param name="timeProvider">Names the time of an entry</param>
/// <param name="logger">Receives kind, origin, outcome, count and duration</param>
public sealed class AssistantActionExecutor(
    IMediator mediator,
    IAssistantReadRepository notes,
    INoteStateRepository facts,
    AssistantActionCurrentValues current,
    IAssistantActionLogRepository audit,
    TimeProvider timeProvider,
    ILogger<AssistantActionExecutor> logger)
{
    private static readonly SemaphoreSlim OneAtATime = new(1, 1);

    public async Task<AssistantActionResult> ExecuteAsync(
        PendingAssistantAction action, AssistantActionOrigin origin, CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        await OneAtATime.WaitAsync(cancellationToken);
        AssistantActionResult result;
        try
        {
            result = await RunAsync(action, origin, cancellationToken);
        }
        finally
        {
            OneAtATime.Release();
        }

        Log(action.Kind, origin, result, started);
        return result;
    }

    public async Task<AssistantActionResult?> UndoAsync(Guid logId, CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        await OneAtATime.WaitAsync(cancellationToken);
        AssistantActionResult? result;
        try
        {
            result = await RunUndoAsync(logId, cancellationToken);
        }
        finally
        {
            OneAtATime.Release();
        }

        if (result is not null)
        {
            Log(result.Kind, AssistantActionOrigin.Undo, result, started);
        }

        return result;
    }

    private async Task<AssistantActionResult> RunAsync(
        PendingAssistantAction action, AssistantActionOrigin origin, CancellationToken cancellationToken)
    {
        if (!AssistantActionValueRules.IsValid(action.Kind, action.Value) || action.TargetIds.Count > AssistantActionDefaults.MaxTargets
            || (IsNoteKind(action.Kind) && action.TargetIds.Count == 0))
        {
            return await LogAsync(action.Kind, origin, AssistantActionOutcome.Refused, [], null, null, cancellationToken);
        }

        try
        {
            return action.Kind switch
            {
                AssistantActionKind.FetchNow => await FetchAsync(origin, cancellationToken),
                AssistantActionKind.NotesDone or AssistantActionKind.NotesKeptOpen =>
                    await SetFactsAsync(action, origin, cancellationToken),
                _ => await SetSettingAsync(action.Kind, action.Value!, origin, cancellationToken),
            };
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("An assistant action failed: {Kind}, {ExceptionType}", action.Kind, exception.GetType().Name);
            return await LogAsync(action.Kind, origin, AssistantActionOutcome.Failed, [], null, null, cancellationToken);
        }
    }

    private async Task<AssistantActionResult> FetchAsync(AssistantActionOrigin origin, CancellationToken cancellationToken)
    {
        var started = await mediator.Send(new StartPipelinePassCommand(), cancellationToken);
        var outcome = started == StartPipelinePassResult.Started ? AssistantActionOutcome.Executed : AssistantActionOutcome.AlreadyRunning;
        return await LogAsync(AssistantActionKind.FetchNow, origin, outcome, [], null, null, cancellationToken);
    }

    private async Task<AssistantActionResult> SetFactsAsync(
        PendingAssistantAction action, AssistantActionOrigin origin, CancellationToken cancellationToken)
    {
        var ids = action.TargetIds.Distinct().ToList();
        if (!await AllVisibleAsync(ids, cancellationToken))
        {
            return await LogAsync(action.Kind, origin, AssistantActionOutcome.TargetGone, [], null, null, cancellationToken);
        }

        var fact = FactOf(action.Kind);
        var wanted = AssistantActionValueRules.IsTrue(action.Value);
        var withFact = (await facts.ListWithFactAsync(ids, fact, cancellationToken)).ToHashSet();
        var changing = ids.Where(id => withFact.Contains(id) != wanted).ToList();
        var before = AssistantActionValueRules.Flag(!wanted);
        if (changing.Count == 0)
        {
            return await LogAsync(action.Kind, origin, AssistantActionOutcome.NothingToChange, [], before, action.Value, cancellationToken);
        }

        var changed = await SendFactsAsync(changing, fact, wanted, cancellationToken);
        return await LogAsync(
            action.Kind, origin, changed.Count == 0 ? AssistantActionOutcome.TargetGone : AssistantActionOutcome.Executed,
            changed, before, action.Value, cancellationToken);
    }

    private async Task<AssistantActionResult> SetSettingAsync(
        AssistantActionKind kind, string value, AssistantActionOrigin origin, CancellationToken cancellationToken)
    {
        var now = await current.ReadAsync(kind, cancellationToken);
        if (string.Equals(now, value, StringComparison.Ordinal))
        {
            return await LogAsync(kind, origin, AssistantActionOutcome.NothingToChange, [], now, value, cancellationToken);
        }

        await SendSettingAsync(kind, value, cancellationToken);
        return await LogAsync(kind, origin, AssistantActionOutcome.Executed, [], now, value, cancellationToken);
    }

    private async Task<AssistantActionResult?> RunUndoAsync(Guid logId, CancellationToken cancellationToken)
    {
        var entry = await audit.FindAsync(logId, cancellationToken);
        if (entry is null)
        {
            return null;
        }

        if (!AssistantActionUndoRule.CanTry(entry) || !AssistantActionValueRules.IsValid(entry.Kind, entry.BeforeValue))
        {
            return new AssistantActionResult(null, entry.Kind, AssistantActionOutcome.Refused, [], entry.BeforeValue, entry.AfterValue);
        }

        try
        {
            if (!await StillAsSetAsync(entry, cancellationToken))
            {
                return new AssistantActionResult(
                    null, entry.Kind, AssistantActionOutcome.ChangedMeanwhile, [], entry.AfterValue, entry.BeforeValue);
            }

            var changed = IsNoteKind(entry.Kind)
                ? await SendFactsAsync(entry.TargetIds, FactOf(entry.Kind), AssistantActionValueRules.IsTrue(entry.BeforeValue), cancellationToken)
                : await SendSettingThenNoIdsAsync(entry.Kind, entry.BeforeValue!, cancellationToken);
            var undo = Entry(entry.Kind, AssistantActionOrigin.Undo, AssistantActionOutcome.Executed, changed, entry.AfterValue, entry.BeforeValue);
            if (!await audit.AddUndoAsync(entry.Id, undo, cancellationToken))
            {
                return new AssistantActionResult(null, entry.Kind, AssistantActionOutcome.Refused, [], entry.AfterValue, entry.BeforeValue);
            }

            return new AssistantActionResult(undo.Id, entry.Kind, AssistantActionOutcome.Executed, changed, entry.AfterValue, entry.BeforeValue);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("An undo of an assistant action failed: {Kind}, {ExceptionType}", entry.Kind, exception.GetType().Name);
            return new AssistantActionResult(null, entry.Kind, AssistantActionOutcome.Failed, [], entry.AfterValue, entry.BeforeValue);
        }
    }

    private async Task<bool> StillAsSetAsync(AssistantActionLogEntry entry, CancellationToken cancellationToken)
    {
        if (!IsNoteKind(entry.Kind))
        {
            return string.Equals(await current.ReadAsync(entry.Kind, cancellationToken), entry.AfterValue, StringComparison.Ordinal);
        }

        if (entry.TargetIds.Length == 0 || !await AllVisibleAsync(entry.TargetIds, cancellationToken))
        {
            return false;
        }

        var wanted = AssistantActionValueRules.IsTrue(entry.AfterValue);
        var withFact = (await facts.ListWithFactAsync(entry.TargetIds, FactOf(entry.Kind), cancellationToken)).ToHashSet();
        return entry.TargetIds.All(id => withFact.Contains(id) == wanted);
    }

    private async Task<bool> AllVisibleAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        foreach (var id in ids)
        {
            if (await notes.FindNoteAsync(id, cancellationToken) is null)
            {
                return false;
            }
        }

        return true;
    }

    private async Task<List<Guid>> SendFactsAsync(
        IReadOnlyCollection<Guid> ids, NoteFact fact, bool set, CancellationToken cancellationToken)
    {
        var changed = new List<Guid>(ids.Count);
        foreach (var id in ids)
        {
            if (await mediator.Send(new SetNoteFactCommand(id, fact, set), cancellationToken) == NoteFactResult.Changed)
            {
                changed.Add(id);
            }
        }

        return changed;
    }

    private async Task<List<Guid>> SendSettingThenNoIdsAsync(AssistantActionKind kind, string value, CancellationToken cancellationToken)
    {
        await SendSettingAsync(kind, value, cancellationToken);
        return [];
    }

    private Task SendSettingAsync(AssistantActionKind kind, string value, CancellationToken cancellationToken) => kind switch
    {
        AssistantActionKind.DailyTokenLimit when AssistantActionValueRules.TryParseBudget(value, out var tokens) =>
            mediator.Send(new SetDailyTokenBudgetCommand(tokens), cancellationToken),
        AssistantActionKind.NoteLanguage => mediator.Send(new SetNoteLanguageCommand(value), cancellationToken),
        AssistantActionKind.SpokenReplies => mediator.Send(new SetSpokenRepliesCommand(AssistantActionValueRules.IsTrue(value)), cancellationToken),
        AssistantActionKind.ReplyVoice => mediator.Send(new SetReplyVoiceCommand(value), cancellationToken),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    private async Task<AssistantActionResult> LogAsync(
        AssistantActionKind kind,
        AssistantActionOrigin origin,
        AssistantActionOutcome outcome,
        IReadOnlyList<Guid> changed,
        string? before,
        string? after,
        CancellationToken cancellationToken)
    {
        var entry = Entry(kind, origin, outcome, changed, before, after);
        try
        {
            await audit.AddAsync(entry, cancellationToken);
            return new AssistantActionResult(entry.Id, kind, outcome, changed, before, after);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("The audit entry of an assistant action could not be stored: {Kind}, {ExceptionType}", kind, exception.GetType().Name);
            return new AssistantActionResult(null, kind, outcome, changed, before, after);
        }
    }

    private AssistantActionLogEntry Entry(
        AssistantActionKind kind,
        AssistantActionOrigin origin,
        AssistantActionOutcome outcome,
        IReadOnlyList<Guid> changed,
        string? before,
        string? after) => new()
    {
        Id = Guid.NewGuid(),
        CreatedUtc = timeProvider.GetUtcNow().UtcDateTime,
        Kind = kind,
        Origin = origin,
        Outcome = outcome,
        TargetCount = (short)changed.Count,
        TargetIds = [.. changed],
        BeforeValue = AssistantActionValueRules.IsValid(kind, before) ? before : null,
        AfterValue = AssistantActionValueRules.IsValid(kind, after) ? after : null,
    };

    private void Log(AssistantActionKind kind, AssistantActionOrigin origin, AssistantActionResult result, long started) =>
        logger.LogInformation(
            "An assistant action ended: {Kind}, {Origin}, {Outcome}, {Targets} note(s), {DurationMs} ms",
            kind, origin, result.Outcome, result.ChangedIds.Count, (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds);

    private static bool IsNoteKind(AssistantActionKind kind) =>
        kind is AssistantActionKind.NotesDone or AssistantActionKind.NotesKeptOpen;

    private static NoteFact FactOf(AssistantActionKind kind) =>
        kind == AssistantActionKind.NotesDone ? NoteFact.Done : NoteFact.KeptOpen;
}
