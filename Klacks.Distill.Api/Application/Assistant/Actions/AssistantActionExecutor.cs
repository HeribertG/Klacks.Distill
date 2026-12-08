// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Models.Assistant;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Assistant.Actions;

/// <summary>
/// The only writer of the assistant's actions. It is fail-closed: a change and its audit entry are written in one transaction, so an
/// action is reported Executed only when both were stored; if anything of it fails, nothing is stored and the outcome is Failed.
/// Execute checks the value against the domain of its kind and the notes against what the assistant may see (all of them, or nothing
/// happens: TargetGone), reads the current value and sends the narrow command only where something changes (a note whose fact is
/// already as wanted is left alone and not logged, so its undo never touches it). A fetch cannot be rolled back, so its audit entry is
/// written before the pass starts and committed after; only a failing commit after the start leaves a running pass reported Failed.
/// Undo runs the inverse of an entry while the entry exists and the value is still the one it set (otherwise ChangedMeanwhile and
/// nothing is written), together with its own entry and the undone mark. The undo of "done" only clears "done" (SetNoteFactCommand.Undo),
/// so it never pins a note; the pin set by a reopen stays when that reopen is undone. Outcomes without a change (Refused, TargetGone,
/// NothingToChange, AlreadyRunning, Failed) are logged on a best-effort basis. Only the wait for the turn is cancellable: once the
/// executor writes, it finishes without the caller's token. Executions and undos run one at a time; logs carry kind, origin, outcome,
/// count and duration, never a value or a note. A session restricted to the recovery way may not raise the daily token limit, neither by
/// a confirmed card nor by an undo of a lowering (<see cref="DailyTokenBudgetRules"/>): that ends Refused and changes nothing.
/// </summary>
/// <param name="mediator">Sends the narrow commands</param>
/// <param name="notes">Tells which notes the assistant may see and which of them have a fact set</param>
/// <param name="current">Reads the current value of a setting</param>
/// <param name="audit">Stores the audit entries</param>
/// <param name="transactions">Opens the transaction of a change and its audit entry</param>
/// <param name="timeProvider">Names the time of an entry</param>
/// <param name="session">Tells whether the session of the request is restricted to the recovery way</param>
/// <param name="logger">Receives kind, origin, outcome, count and duration</param>
public sealed class AssistantActionExecutor(
    IMediator mediator,
    IAssistantReadRepository notes,
    AssistantActionCurrentValues current,
    IAssistantActionLogRepository audit,
    IAssistantActionTransactions transactions,
    TimeProvider timeProvider,
    IOwnerSessionState session,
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
            result = await RunAsync(action, origin);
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
            result = await RunUndoAsync(logId);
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

    private async Task<AssistantActionResult> RunAsync(PendingAssistantAction action, AssistantActionOrigin origin)
    {
        if (!AssistantActionValueRules.IsValid(action.Kind, action.Value) || action.TargetIds.Count > AssistantActionDefaults.MaxTargets
            || (IsNoteKind(action.Kind) && action.TargetIds.Count == 0))
        {
            return await RecordAsync(action.Kind, origin, AssistantActionOutcome.Refused, null, null);
        }

        try
        {
            return action.Kind switch
            {
                AssistantActionKind.FetchNow => await FetchAsync(origin),
                AssistantActionKind.NotesDone or AssistantActionKind.NotesKeptOpen => await SetFactsAsync(action, origin),
                _ => await SetSettingAsync(action.Kind, action.Value!, origin),
            };
        }
        catch (Exception exception)
        {
            logger.LogWarning("An assistant action failed: {Kind}, {ExceptionType}", action.Kind, exception.GetType().Name);
            return await RecordAsync(action.Kind, origin, AssistantActionOutcome.Failed, null, null);
        }
    }

    private async Task<AssistantActionResult> FetchAsync(AssistantActionOrigin origin)
    {
        var entry = Entry(AssistantActionKind.FetchNow, origin, AssistantActionOutcome.Executed, [], null, null);
        await using (var transaction = await transactions.BeginAsync(CancellationToken.None))
        {
            await audit.AddAsync(entry, CancellationToken.None);
            if (await mediator.Send(new StartPipelinePassCommand(), CancellationToken.None) == StartPipelinePassResult.Started)
            {
                await transaction.CommitAsync(CancellationToken.None);
                return Result(entry);
            }
        }

        return await RecordAsync(AssistantActionKind.FetchNow, origin, AssistantActionOutcome.AlreadyRunning, null, null);
    }

    private async Task<AssistantActionResult> SetFactsAsync(PendingAssistantAction action, AssistantActionOrigin origin)
    {
        var ids = action.TargetIds.Distinct().ToList();
        if (!await AllVisibleAsync(ids))
        {
            return await RecordAsync(action.Kind, origin, AssistantActionOutcome.TargetGone, null, null);
        }

        var fact = FactOf(action.Kind);
        var wanted = AssistantActionValueRules.IsTrue(action.Value);
        var withFact = (await notes.ListNoteIdsWithFactAsync(ids, fact, CancellationToken.None)).ToHashSet();
        var changing = ids.Where(id => withFact.Contains(id) != wanted).ToList();
        var before = AssistantActionValueRules.Flag(!wanted);
        if (changing.Count == 0)
        {
            return await RecordAsync(action.Kind, origin, AssistantActionOutcome.NothingToChange, before, action.Value);
        }

        await using var transaction = await transactions.BeginAsync(CancellationToken.None);
        var changed = await SendFactsAsync(changing, fact, wanted);
        var entry = Entry(
            action.Kind, origin, changed.Count == 0 ? AssistantActionOutcome.TargetGone : AssistantActionOutcome.Executed,
            changed, before, action.Value);
        await audit.AddAsync(entry, CancellationToken.None);
        await transaction.CommitAsync(CancellationToken.None);
        return Result(entry);
    }

    private async Task<AssistantActionResult> SetSettingAsync(AssistantActionKind kind, string value, AssistantActionOrigin origin)
    {
        var now = await current.ReadAsync(kind, CancellationToken.None);
        if (string.Equals(now, value, StringComparison.Ordinal))
        {
            return await RecordAsync(kind, origin, AssistantActionOutcome.NothingToChange, now, value);
        }

        if (RaisesBudgetInRestrictedSession(kind, now, value))
        {
            return await RecordAsync(kind, origin, AssistantActionOutcome.Refused, now, value);
        }

        await using var transaction = await transactions.BeginAsync(CancellationToken.None);
        await SendSettingAsync(kind, value);
        var entry = Entry(kind, origin, AssistantActionOutcome.Executed, [], now, value);
        await audit.AddAsync(entry, CancellationToken.None);
        await transaction.CommitAsync(CancellationToken.None);
        return Result(entry);
    }

    private async Task<AssistantActionResult?> RunUndoAsync(Guid logId)
    {
        var entry = await audit.FindAsync(logId, CancellationToken.None);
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
            if (!await StillAsSetAsync(entry))
            {
                return new AssistantActionResult(
                    null, entry.Kind, AssistantActionOutcome.ChangedMeanwhile, [], entry.AfterValue, entry.BeforeValue);
            }

            if (RaisesBudgetInRestrictedSession(entry.Kind, entry.AfterValue, entry.BeforeValue))
            {
                return new AssistantActionResult(null, entry.Kind, AssistantActionOutcome.Refused, [], entry.AfterValue, entry.BeforeValue);
            }

            await using var transaction = await transactions.BeginAsync(CancellationToken.None);
            var changed = IsNoteKind(entry.Kind)
                ? await SendFactsAsync(entry.TargetIds, FactOf(entry.Kind), AssistantActionValueRules.IsTrue(entry.BeforeValue), undo: true)
                : await SendSettingThenNoIdsAsync(entry.Kind, entry.BeforeValue!);
            var undo = Entry(entry.Kind, AssistantActionOrigin.Undo, AssistantActionOutcome.Executed, changed, entry.AfterValue, entry.BeforeValue);
            if (!await audit.AddUndoAsync(entry.Id, undo, CancellationToken.None))
            {
                return new AssistantActionResult(null, entry.Kind, AssistantActionOutcome.Refused, [], entry.AfterValue, entry.BeforeValue);
            }

            await transaction.CommitAsync(CancellationToken.None);
            return Result(undo);
        }
        catch (Exception exception)
        {
            logger.LogWarning("An undo of an assistant action failed: {Kind}, {ExceptionType}", entry.Kind, exception.GetType().Name);
            return new AssistantActionResult(null, entry.Kind, AssistantActionOutcome.Failed, [], entry.AfterValue, entry.BeforeValue);
        }
    }

    private bool RaisesBudgetInRestrictedSession(AssistantActionKind kind, string? from, string? to) =>
        kind == AssistantActionKind.DailyTokenLimit
        && session.RecoveryRestricted
        && (!AssistantActionValueRules.TryParseBudget(from, out var current)
            || !AssistantActionValueRules.TryParseBudget(to, out var wanted)
            || !DailyTokenBudgetRules.MayChange(recoveryRestricted: true, current, wanted));

    private async Task<bool> StillAsSetAsync(AssistantActionLogEntry entry)
    {
        if (!IsNoteKind(entry.Kind))
        {
            return string.Equals(await current.ReadAsync(entry.Kind, CancellationToken.None), entry.AfterValue, StringComparison.Ordinal);
        }

        if (entry.TargetIds.Length == 0 || !await AllVisibleAsync(entry.TargetIds))
        {
            return false;
        }

        var wanted = AssistantActionValueRules.IsTrue(entry.AfterValue);
        var withFact = (await notes.ListNoteIdsWithFactAsync(entry.TargetIds, FactOf(entry.Kind), CancellationToken.None)).ToHashSet();
        return entry.TargetIds.All(id => withFact.Contains(id) == wanted);
    }

    private async Task<bool> AllVisibleAsync(IReadOnlyCollection<Guid> ids)
    {
        foreach (var id in ids)
        {
            if (await notes.FindNoteAsync(id, CancellationToken.None) is null)
            {
                return false;
            }
        }

        return true;
    }

    private async Task<List<Guid>> SendFactsAsync(IReadOnlyCollection<Guid> ids, NoteFact fact, bool set, bool undo = false)
    {
        var changed = new List<Guid>(ids.Count);
        foreach (var id in ids)
        {
            if (await mediator.Send(new SetNoteFactCommand(id, fact, set, undo), CancellationToken.None) == NoteFactResult.Changed)
            {
                changed.Add(id);
            }
        }

        return changed;
    }

    private async Task<List<Guid>> SendSettingThenNoIdsAsync(AssistantActionKind kind, string value)
    {
        await SendSettingAsync(kind, value);
        return [];
    }

    private Task SendSettingAsync(AssistantActionKind kind, string value) => kind switch
    {
        AssistantActionKind.DailyTokenLimit when AssistantActionValueRules.TryParseBudget(value, out var tokens) =>
            mediator.Send(new SetDailyTokenBudgetCommand(tokens), CancellationToken.None),
        AssistantActionKind.NoteLanguage => mediator.Send(new SetNoteLanguageCommand(value), CancellationToken.None),
        AssistantActionKind.SpokenReplies =>
            mediator.Send(new SetSpokenRepliesCommand(AssistantActionValueRules.IsTrue(value)), CancellationToken.None),
        AssistantActionKind.ReplyVoice => mediator.Send(new SetReplyVoiceCommand(value), CancellationToken.None),
        AssistantActionKind.AutomaticReading =>
            mediator.Send(new SetAutoPollingCommand(AssistantActionValueRules.IsTrue(value)), CancellationToken.None),
        AssistantActionKind.ReadingInterval when AssistantActionValueRules.TryParseInterval(value, out var minutes) =>
            mediator.Send(new SetPollIntervalCommand(minutes), CancellationToken.None),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    private async Task<AssistantActionResult> RecordAsync(
        AssistantActionKind kind, AssistantActionOrigin origin, AssistantActionOutcome outcome, string? before, string? after)
    {
        var entry = Entry(kind, origin, outcome, [], before, after);
        try
        {
            await audit.AddAsync(entry, CancellationToken.None);
            return Result(entry);
        }
        catch (Exception exception)
        {
            logger.LogWarning("The audit entry of an assistant action could not be stored: {Kind}, {ExceptionType}", kind, exception.GetType().Name);
            return new AssistantActionResult(null, kind, outcome, [], before, after);
        }
    }

    private static AssistantActionResult Result(AssistantActionLogEntry entry) =>
        new(entry.Id, entry.Kind, entry.Outcome, entry.TargetIds, entry.BeforeValue, entry.AfterValue);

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

    private void Log(AssistantActionKind kind, AssistantActionOrigin origin, AssistantActionResult ended, long started) =>
        logger.LogInformation(
            "An assistant action ended: {Kind}, {Origin}, {Outcome}, {Targets} note(s), {DurationMs} ms",
            kind, origin, ended.Outcome, ended.ChangedIds.Count, (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds);

    private static bool IsNoteKind(AssistantActionKind kind) =>
        kind is AssistantActionKind.NotesDone or AssistantActionKind.NotesKeptOpen;

    private static NoteFact FactOf(AssistantActionKind kind) =>
        kind == AssistantActionKind.NotesDone ? NoteFact.Done : NoteFact.KeptOpen;
}
