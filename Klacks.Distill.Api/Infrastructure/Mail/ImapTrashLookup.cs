// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Infrastructure.Mail;

/// <summary>
/// Tells a deleted mail from a moved one (owner decision of 2026-12-08). A checked UID that just left the folder (gone, with a
/// Message-ID handed on) is searched for in the mailbox's trash folder by its Message-ID: found there it is deleted, not found it
/// stays gone (moved). Never more than <c>maxLookups</c> searches per pass, newest UIDs first; the gone UIDs beyond that are left out
/// of the answer, so their stored state stays and the next pass asks again. The decision is conservative: without a trash folder
/// (no SPECIAL-USE <c>\Trash</c>) or after a refused search, a mail stays gone and never closes a task on a guess. A broken
/// connection leaves out every UID not yet found, so it is asked again, and is reported as a lost connection; a cancellation of the
/// pass is passed on.
/// </summary>
internal static class ImapTrashLookup
{
    /// <param name="states">What the flags fetch came to; returned unchanged when it failed or nothing just left the folder</param>
    /// <param name="messageIds">Per check UID not stored as gone yet its Message-ID; null for none</param>
    /// <param name="maxLookups">The most trash searches of one pass</param>
    /// <param name="openTrash">Opens the trash folder read-only; false when the mailbox names none</param>
    /// <param name="isInTrash">Searches the opened trash folder for one Message-ID</param>
    /// <param name="cancellationToken">Cancels the pass</param>
    internal static async Task<ImapReadStateResult> ResolveAsync(
        ImapReadStateResult states,
        IReadOnlyDictionary<long, string>? messageIds,
        int maxLookups,
        Func<CancellationToken, Task<bool>> openTrash,
        Func<string, CancellationToken, Task<bool>> isInTrash,
        CancellationToken cancellationToken)
    {
        if (states.ErrorType is not null || messageIds is not { Count: > 0 })
        {
            return states;
        }

        var wanted = states.Checked
            .Where(pair => pair.Value == SourceReadState.Gone && messageIds.ContainsKey(pair.Key))
            .Select(pair => pair.Key)
            .OrderByDescending(uid => uid)
            .ToList();
        if (wanted.Count == 0)
        {
            return states;
        }

        var resolved = new Dictionary<long, SourceReadState>(states.Checked);
        var found = new HashSet<long>();
        try
        {
            if (!await openTrash(cancellationToken))
            {
                return states;
            }

            foreach (var uid in wanted.Take(maxLookups))
            {
                if (await isInTrash(messageIds[uid], cancellationToken))
                {
                    resolved[uid] = SourceReadState.Deleted;
                    found.Add(uid);
                }
            }

            foreach (var uid in wanted.Skip(maxLookups))
            {
                resolved.Remove(uid);
            }

            return states with { Checked = resolved };
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            var connectionLost = exception is OperationCanceledException || ImapConnectionFailures.IsConnectionLevel(exception);
            if (connectionLost)
            {
                foreach (var uid in wanted.Where(uid => !found.Contains(uid)))
                {
                    resolved.Remove(uid);
                }
            }
            else
            {
                foreach (var uid in wanted.Skip(maxLookups))
                {
                    resolved.Remove(uid);
                }
            }

            return states with { Checked = resolved, ConnectionLost = connectionLost, ErrorType = exception.GetType().Name };
        }
    }
}
