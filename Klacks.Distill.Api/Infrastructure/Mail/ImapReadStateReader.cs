// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using MailKit;

namespace Klacks.Distill.Api.Infrastructure.Mail;

/// <summary>
/// Asks a folder that is open read-only for the flags of the new messages and of the stored notes to check, in one fetch of UID and
/// FLAGS only (<see cref="FlagsOnly"/>; a flags fetch never sets <c>\Seen</c>, RFC 9051 §6.4.5). The stored UIDs are asked for only
/// while the folder has the UID validity they were stored under. Nothing to ask sends no command. A failed fetch gives no state and
/// the failure's type; a cancellation of the pass is passed on, and a cancellation the pass did not ask for (an internal timeout of
/// the client) counts as a lost connection, so the session is not logged out and the read does not fail on the logout.
/// </summary>
internal static class ImapReadStateReader
{
    internal static readonly FetchRequest FlagsOnly = new(MessageSummaryItems.UniqueId | MessageSummaryItems.Flags);

    /// <param name="request">The stored UIDs to check and the UID validity they belong to</param>
    /// <param name="folderUidValidity">The UID validity of the opened folder</param>
    /// <param name="newUids">The UIDs of the messages read in this pass</param>
    /// <param name="fetchFlags">Runs the flags-only fetch for the given UIDs and returns every answer line</param>
    /// <param name="cancellationToken">Cancels the pass</param>
    internal static async Task<ImapReadStateResult> ReadAsync(
        MailReadStateRequest request,
        long folderUidValidity,
        IReadOnlyList<long> newUids,
        Func<IReadOnlyList<long>, CancellationToken, Task<IReadOnlyList<ImapFlagAnswer>>> fetchFlags,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<long> checkUids = request.UidValidity == folderUidValidity ? request.CheckUids : [];
        var asked = checkUids.Concat(newUids).Distinct().ToList();
        if (asked.Count == 0)
        {
            return ImapReadStateResult.Nothing;
        }

        IReadOnlyList<ImapFlagAnswer> answers;
        try
        {
            answers = await fetchFlags(asked, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            return ImapReadStateResult.Nothing with
            {
                ConnectionLost = exception is OperationCanceledException || ImapConnectionFailures.IsConnectionLevel(exception),
                ErrorType = exception.GetType().Name,
            };
        }

        return new ImapReadStateResult(
            ImapReadStateMapper.Checked(checkUids, answers), ImapReadStateMapper.Captured(newUids, answers), false, null);
    }

    /// <param name="messages">The messages read in this pass</param>
    /// <param name="captured">Read state per UID of those messages</param>
    internal static IReadOnlyList<SourceMessage> WithCaptureStates(
        IReadOnlyList<SourceMessage> messages, IReadOnlyDictionary<long, SourceReadState> captured) =>
        messages
            .Select(message => captured.TryGetValue(message.Uid, out var state) ? message with { ReadStateAtCapture = state } : message)
            .ToList();
}
