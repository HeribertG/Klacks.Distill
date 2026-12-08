// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Assistant.Skills;

/// <summary>
/// Reads the filters of a note list from the arguments of a skill call and declares them for the model. A value that does not fit
/// (an unknown state, kind or sort, an id that is none, an importance outside the range, a date that is not an ISO date) is refused
/// with a code and never defaulted; so is the first or the last day a date can hold (their day range cannot be computed). A date
/// is a day of the installation time zone (<see cref="IDistillClock"/>): "received on" is that whole day, "received since" starts at its beginning, "received before" is exclusive; filters given together narrow each other.
/// The list filters default to open notes, the count filters to all states.
/// </summary>
internal static class AssistantNoteQueryReader
{
    private static readonly string[] States =
        [AssistantSkillParameterNames.StateOpen, AssistantSkillParameterNames.StateSteppedBack, AssistantSkillParameterNames.StateDone, AssistantSkillParameterNames.StateAll];

    private static readonly string[] Kinds =
        [AssistantSkillParameterNames.KindRequest, AssistantSkillParameterNames.KindReply, AssistantSkillParameterNames.KindNotification];

    private static readonly string[] Sorts = [AssistantSkillParameterNames.SortImportance, AssistantSkillParameterNames.SortReceived];

    private static readonly string TakeDescription =
        $"How many notes at most, 1 to {AssistantDefaults.MaxListItems} (default {AssistantDefaults.MaxListItems}).";

    private static readonly SkillParameter MinImportanceParameter =
        new(AssistantSkillParameterNames.MinImportance, "Only notes with at least this importance, 1 to 5.", SkillParameterType.Integer, false);

    private static readonly SkillParameter KindParameter =
        new(AssistantSkillParameterNames.Kind, "Only notes of this kind.", SkillParameterType.Enum, false, Kinds);

    private static readonly SkillParameter AccountParameter =
        new(AssistantSkillParameterNames.AccountId, "Only notes of this account (an id from list_accounts).", SkillParameterType.String, false);

    private static readonly SkillParameter HasDeadlineParameter =
        new(AssistantSkillParameterNames.HasDeadline, "true: only notes with a deadline; false: only notes without one.", SkillParameterType.Boolean, false);

    private static readonly SkillParameter ReceivedOnParameter =
        new(AssistantSkillParameterNames.ReceivedOn, "Only messages received on this day (yyyy-MM-dd, the owner's local day; use today's date for \"today\").", SkillParameterType.Date, false);

    private static readonly SkillParameter ReceivedSinceParameter =
        new(AssistantSkillParameterNames.ReceivedSince, "Only messages received on or after this day (yyyy-MM-dd, the owner's local day).", SkillParameterType.Date, false);

    private static readonly SkillParameter ReceivedBeforeParameter =
        new(AssistantSkillParameterNames.ReceivedBefore, "Only messages received before this day (yyyy-MM-dd, the owner's local day).", SkillParameterType.Date, false);

    internal static IReadOnlyList<SkillParameter> FilterParameters { get; } =
    [
        new(AssistantSkillParameterNames.State, "Which notes: open (default), done (also the notes marked \"read\", \"moved\" or \"deleted\"), stepped_back (only the notes Distill marked \"read\", \"moved\" or \"deleted\" because their message was read, moved or deleted in its source), or all.", SkillParameterType.Enum, false, States),
        MinImportanceParameter,
        KindParameter,
        AccountParameter,
        HasDeadlineParameter,
        ReceivedOnParameter,
        ReceivedSinceParameter,
        ReceivedBeforeParameter,
        new(AssistantSkillParameterNames.Sort, "importance (default): most important first; received: newest first.", SkillParameterType.Enum, false, Sorts),
        new(AssistantSkillParameterNames.Take, TakeDescription, SkillParameterType.Integer, false),
    ];

    internal static IReadOnlyList<SkillParameter> CountParameters { get; } =
    [
        new(AssistantSkillParameterNames.State, "Which notes the total counts: all (default), open, done (also the notes marked \"read\" or \"moved\") or stepped_back (only the notes marked \"read\" or \"moved\").", SkillParameterType.Enum, false, States),
        MinImportanceParameter,
        KindParameter,
        AccountParameter,
        HasDeadlineParameter,
        ReceivedOnParameter,
        ReceivedSinceParameter,
        ReceivedBeforeParameter,
    ];

    internal static bool TryRead(
        IReadOnlyDictionary<string, object?> parameters, IDistillClock clock, out AssistantNoteQuery query, out string errorCode) =>
        TryRead(parameters, clock, NoteStateFilter.Open, out query, out errorCode);

    internal static bool TryRead(
        IReadOnlyDictionary<string, object?> parameters, IDistillClock clock, NoteStateFilter defaultState, out AssistantNoteQuery query,
        out string errorCode)
    {
        query = new AssistantNoteQuery();
        errorCode = string.Empty;

        if (!TryName(parameters, AssistantSkillParameterNames.State, States, out var state)
            || !TryName(parameters, AssistantSkillParameterNames.Kind, Kinds, out var kind)
            || !TryName(parameters, AssistantSkillParameterNames.Sort, Sorts, out var sort)
            || !TryImportance(parameters, out var minImportance)
            || !TryHasDeadline(parameters, out var hasDeadline)
            || !TryDate(parameters, AssistantSkillParameterNames.ReceivedOn, out var on)
            || !TryDate(parameters, AssistantSkillParameterNames.ReceivedSince, out var sinceDay)
            || !TryDate(parameters, AssistantSkillParameterNames.ReceivedBefore, out var beforeDay))
        {
            errorCode = AssistantSkillErrors.InvalidParameter;
            return false;
        }

        if (!TryAccount(parameters, out var accountId))
        {
            errorCode = AssistantSkillErrors.InvalidId;
            return false;
        }

        var since = Later(Start(clock, sinceDay), Start(clock, on));
        var before = Earlier(Start(clock, beforeDay), Start(clock, on?.AddDays(1)));
        query = new AssistantNoteQuery
        {
            State = state switch
            {
                AssistantSkillParameterNames.StateSteppedBack => NoteStateFilter.SteppedBack,
                AssistantSkillParameterNames.StateDone => NoteStateFilter.Done,
                AssistantSkillParameterNames.StateAll => NoteStateFilter.All,
                AssistantSkillParameterNames.StateOpen => NoteStateFilter.Open,
                _ => defaultState,
            },
            MinImportance = minImportance,
            Kind = kind switch
            {
                AssistantSkillParameterNames.KindRequest => NoteKind.Request,
                AssistantSkillParameterNames.KindReply => NoteKind.Reply,
                AssistantSkillParameterNames.KindNotification => NoteKind.Notification,
                _ => null,
            },
            AccountId = accountId,
            HasDeadline = hasDeadline,
            ReceivedSinceUtc = since,
            ReceivedBeforeUtc = before,
            Sort = sort == AssistantSkillParameterNames.SortReceived ? NoteSort.Received : NoteSort.Importance,
            Take = SkillParameterReader.Read(parameters, AssistantSkillParameterNames.Take, AssistantDefaults.MaxListItems),
        };
        return true;
    }

    internal static int ReadTake(IReadOnlyDictionary<string, object?> parameters) =>
        SkillParameterReader.Read(parameters, AssistantSkillParameterNames.Take, AssistantDefaults.MaxListItems);

    private static bool Present(IReadOnlyDictionary<string, object?> parameters, string name) =>
        parameters.TryGetValue(name, out var raw) && SkillParameterValueUnwrapper.Unwrap(raw) is { } value
        && !(value is string text && string.IsNullOrWhiteSpace(text));

    private static bool TryName(IReadOnlyDictionary<string, object?> parameters, string name, string[] allowed, out string? value)
    {
        value = null;
        if (!Present(parameters, name))
        {
            return true;
        }

        var text = SkillParameterReader.Read<string>(parameters, name)?.Trim();
        value = allowed.FirstOrDefault(entry => string.Equals(entry, text, StringComparison.OrdinalIgnoreCase));
        return value is not null;
    }

    private static bool TryImportance(IReadOnlyDictionary<string, object?> parameters, out int? importance)
    {
        importance = null;
        if (!Present(parameters, AssistantSkillParameterNames.MinImportance))
        {
            return true;
        }

        var value = SkillParameterReader.Read(parameters, AssistantSkillParameterNames.MinImportance, int.MinValue);
        if (value is < DistillerDefaults.MinImportance or > DistillerDefaults.MaxImportance)
        {
            return false;
        }

        importance = value;
        return true;
    }

    private static bool TryHasDeadline(IReadOnlyDictionary<string, object?> parameters, out bool? hasDeadline)
    {
        hasDeadline = null;
        if (!Present(parameters, AssistantSkillParameterNames.HasDeadline))
        {
            return true;
        }

        var raw = SkillParameterValueUnwrapper.Unwrap(parameters[AssistantSkillParameterNames.HasDeadline]);
        if (!SkillParameterConverter.TryConvert(typeof(bool), raw!, out var converted) || converted is not bool flag)
        {
            return false;
        }

        hasDeadline = flag;
        return true;
    }

    private static bool TryDate(IReadOnlyDictionary<string, object?> parameters, string name, out DateOnly? day)
    {
        day = null;
        if (!Present(parameters, name))
        {
            return true;
        }

        var raw = SkillParameterReader.Read<string>(parameters, name)?.Trim();
        if (!DateOnly.TryParseExact(raw, AssistantSkillConstants.IsoDateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            || date == DateOnly.MinValue || date == DateOnly.MaxValue)
        {
            return false;
        }

        day = date;
        return true;
    }

    private static DateTime? Start(IDistillClock clock, DateOnly? day) => day is { } value ? clock.GetStartOfDayUtc(value) : null;

    private static DateTime? Later(DateTime? first, DateTime? second) =>
        first is null ? second : second is null ? first : first > second ? first : second;

    private static DateTime? Earlier(DateTime? first, DateTime? second) =>
        first is null ? second : second is null ? first : first < second ? first : second;

    private static bool TryAccount(IReadOnlyDictionary<string, object?> parameters, out Guid? accountId)
    {
        accountId = null;
        if (!Present(parameters, AssistantSkillParameterNames.AccountId))
        {
            return true;
        }

        if (!Guid.TryParse(SkillParameterReader.Read<string>(parameters, AssistantSkillParameterNames.AccountId)?.Trim(), out var parsed))
        {
            return false;
        }

        accountId = parsed;
        return true;
    }
}
