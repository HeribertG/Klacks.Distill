// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Assistant.Skills;

/// <summary>
/// Reads the filters of a note list from the arguments of a skill call and declares them for the model. A value that does not fit
/// (an unknown state, kind or sort, an id that is none, an importance outside the range, a date that is not an ISO date) is refused
/// with a code and never defaulted. A date means the start of that day in UTC; "received before" is exclusive.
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

    internal static IReadOnlyList<SkillParameter> FilterParameters { get; } =
    [
        new(AssistantSkillParameterNames.State, "Which notes: open (default), stepped_back (read in their source), done, or all.", SkillParameterType.Enum, false, States),
        new(AssistantSkillParameterNames.MinImportance, "Only notes with at least this importance, 1 to 5.", SkillParameterType.Integer, false),
        new(AssistantSkillParameterNames.Kind, "Only notes of this kind.", SkillParameterType.Enum, false, Kinds),
        new(AssistantSkillParameterNames.AccountId, "Only notes of this account (an id from list_accounts).", SkillParameterType.String, false),
        new(AssistantSkillParameterNames.HasDeadline, "true: only notes with a deadline; false: only notes without one.", SkillParameterType.Boolean, false),
        new(AssistantSkillParameterNames.ReceivedSince, "Only messages received on or after this day (yyyy-MM-dd, UTC).", SkillParameterType.Date, false),
        new(AssistantSkillParameterNames.ReceivedBefore, "Only messages received before this day (yyyy-MM-dd, UTC).", SkillParameterType.Date, false),
        new(AssistantSkillParameterNames.Sort, "importance (default): most important first; received: newest first.", SkillParameterType.Enum, false, Sorts),
        new(AssistantSkillParameterNames.Take, TakeDescription, SkillParameterType.Integer, false),
    ];

    internal static bool TryRead(IReadOnlyDictionary<string, object?> parameters, out AssistantNoteQuery query, out string errorCode)
    {
        query = new AssistantNoteQuery();
        errorCode = string.Empty;

        if (!TryName(parameters, AssistantSkillParameterNames.State, States, out var state)
            || !TryName(parameters, AssistantSkillParameterNames.Kind, Kinds, out var kind)
            || !TryName(parameters, AssistantSkillParameterNames.Sort, Sorts, out var sort)
            || !TryImportance(parameters, out var minImportance)
            || !TryHasDeadline(parameters, out var hasDeadline)
            || !TryDate(parameters, AssistantSkillParameterNames.ReceivedSince, out var since)
            || !TryDate(parameters, AssistantSkillParameterNames.ReceivedBefore, out var before))
        {
            errorCode = AssistantSkillErrors.InvalidParameter;
            return false;
        }

        if (!TryAccount(parameters, out var accountId))
        {
            errorCode = AssistantSkillErrors.InvalidId;
            return false;
        }

        query = new AssistantNoteQuery
        {
            State = state switch
            {
                AssistantSkillParameterNames.StateSteppedBack => NoteStateFilter.SteppedBack,
                AssistantSkillParameterNames.StateDone => NoteStateFilter.Done,
                AssistantSkillParameterNames.StateAll => NoteStateFilter.All,
                _ => NoteStateFilter.Open,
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

    private static bool TryDate(IReadOnlyDictionary<string, object?> parameters, string name, out DateTime? utc)
    {
        utc = null;
        if (!Present(parameters, name))
        {
            return true;
        }

        var raw = SkillParameterReader.Read<string>(parameters, name)?.Trim();
        if (!DateOnly.TryParseExact(raw, AssistantSkillConstants.IsoDateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            return false;
        }

        utc = DateTime.SpecifyKind(date.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);
        return true;
    }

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
