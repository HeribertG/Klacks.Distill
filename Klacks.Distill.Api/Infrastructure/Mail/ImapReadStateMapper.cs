// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using MailKit;

namespace Klacks.Distill.Api.Infrastructure.Mail;

/// <summary>
/// Turns the answer of one completed flags-only fetch into read states. <c>\Seen</c> is read, its absence unread; a message flagged
/// <c>\Deleted</c> is gone (it waits for its removal); a UID answered without flags gives no state. A UID of a stored note that the
/// completed answer does not contain is gone: the message left the folder. A new UID the answer misses gives no state, never gone.
/// Read and gone are always two different states. <see cref="Answered"/> says per UID answered with flags whether the system flag
/// <c>\Answered</c> is set (RFC 9051 §2.3.2); a keyword such as <c>$Forwarded</c> is no system flag and never counts as answered. A UID
/// missing from the answer or answered without flags has no entry. <see cref="ApplyCaptured"/> puts the captured states and the
/// answered flag on the messages read in the pass; a message without a state keeps unknown.
/// </summary>
internal static class ImapReadStateMapper
{
    /// <param name="checkUids">The UIDs of stored notes that were asked for</param>
    /// <param name="answers">Every line of the completed answer</param>
    internal static IReadOnlyDictionary<long, SourceReadState> Checked(IReadOnlyList<long> checkUids, IReadOnlyList<ImapFlagAnswer> answers)
    {
        var flagsByUid = FlagsByUid(answers);
        var states = new Dictionary<long, SourceReadState>();
        foreach (var uid in checkUids.Distinct())
        {
            if (!flagsByUid.TryGetValue(uid, out var flags))
            {
                states[uid] = SourceReadState.Gone;
            }
            else if (flags is { } known)
            {
                states[uid] = StateOf(known);
            }
        }

        return states;
    }

    /// <param name="newUids">The UIDs of the messages read in this pass</param>
    /// <param name="answers">Every line of the completed answer</param>
    internal static IReadOnlyDictionary<long, SourceReadState> Captured(IReadOnlyList<long> newUids, IReadOnlyList<ImapFlagAnswer> answers)
    {
        var flagsByUid = FlagsByUid(answers);
        var states = new Dictionary<long, SourceReadState>();
        foreach (var uid in newUids.Distinct())
        {
            if (flagsByUid.TryGetValue(uid, out var flags) && flags is { } known)
            {
                states[uid] = StateOf(known);
            }
        }

        return states;
    }

    /// <param name="uids">The UIDs asked for</param>
    /// <param name="answers">Every line of the completed answer</param>
    internal static IReadOnlyDictionary<long, bool> Answered(IReadOnlyList<long> uids, IReadOnlyList<ImapFlagAnswer> answers)
    {
        var flagsByUid = FlagsByUid(answers);
        var answered = new Dictionary<long, bool>();
        foreach (var uid in uids.Distinct())
        {
            if (flagsByUid.TryGetValue(uid, out var flags) && flags is { } known)
            {
                answered[uid] = known.HasFlag(MessageFlags.Answered);
            }
        }

        return answered;
    }

    /// <param name="messages">The messages read in this pass</param>
    /// <param name="captured">Read state per UID of those messages</param>
    /// <param name="capturedAnswered">Whether each of those messages carries <c>\Answered</c></param>
    internal static IReadOnlyList<SourceMessage> ApplyCaptured(
        IReadOnlyList<SourceMessage> messages,
        IReadOnlyDictionary<long, SourceReadState> captured,
        IReadOnlyDictionary<long, bool> capturedAnswered) =>
        messages
            .Select(message => captured.TryGetValue(message.Uid, out var state) ? message with { ReadStateAtCapture = state } : message)
            .Select(message => capturedAnswered.TryGetValue(message.Uid, out var answered) ? message with { AnsweredAtCapture = answered } : message)
            .ToList();

    private static Dictionary<long, MessageFlags?> FlagsByUid(IReadOnlyList<ImapFlagAnswer> answers) =>
        answers
            .GroupBy(answer => answer.Uid)
            .ToDictionary(group => group.Key, group => group.Select(answer => answer.Flags).FirstOrDefault(flags => flags is not null));

    private static SourceReadState StateOf(MessageFlags flags)
    {
        if (flags.HasFlag(MessageFlags.Deleted))
        {
            return SourceReadState.Gone;
        }

        return flags.HasFlag(MessageFlags.Seen) ? SourceReadState.Read : SourceReadState.Unread;
    }
}
