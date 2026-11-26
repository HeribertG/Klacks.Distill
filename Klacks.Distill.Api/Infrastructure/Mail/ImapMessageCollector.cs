// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;
using MimeKit;

namespace Klacks.Distill.Api.Infrastructure.Mail;

/// <summary>
/// Fetches and maps messages one by one. A message that cannot be fetched or mapped ends the pass at
/// that message, so one unreadable message is reported instead of failing the whole pass. Cancellation
/// and connection-level failures are not about the message and propagate.
/// </summary>
internal static class ImapMessageCollector
{
    /// <param name="uids">UIDs to read, in the order they are to be processed</param>
    /// <param name="uidValidity">UID validity of the folder, part of every external id</param>
    /// <param name="fetch">Fetches one parsed message by UID</param>
    /// <param name="cancellationToken">Cancels the whole read</param>
    internal static async Task<ImapCollectResult> CollectAsync(
        IReadOnlyList<uint> uids,
        long uidValidity,
        Func<uint, CancellationToken, Task<MimeMessage>> fetch,
        CancellationToken cancellationToken)
    {
        var messages = new List<SourceMessage>(uids.Count);
        foreach (var uid in uids)
        {
            try
            {
                var message = await fetch(uid, cancellationToken);
                messages.Add(ImapMessageMapper.Map(message, uidValidity, uid));
            }
            catch (Exception exception) when (!Propagates(exception, cancellationToken))
            {
                return new ImapCollectResult(messages, uid, exception.GetType().Name);
            }
        }

        return new ImapCollectResult(messages, null, null);
    }

    private static bool Propagates(Exception exception, CancellationToken cancellationToken) =>
        (exception is OperationCanceledException && cancellationToken.IsCancellationRequested)
        || ImapConnectionFailures.IsConnectionLevel(exception);
}
