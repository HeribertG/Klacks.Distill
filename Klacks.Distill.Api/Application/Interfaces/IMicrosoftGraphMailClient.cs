// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// The only way Distill talks to Microsoft Graph: look up the web address of one mail by its Message-ID, read-only, with the
/// delegated <c>Mail.ReadBasic</c> token of the mailbox. When the mail lies in several folders it gives the oldest copy in the Inbox,
/// else the oldest outside Deleted Items, else the oldest in Deleted Items; ambiguous only when the folders cannot be told apart. A failure is a result, never an exception; only a cancellation by the caller
/// propagates. Nothing a method receives or returns is written to a log.
/// </summary>
public interface IMicrosoftGraphMailClient
{
    /// <param name="accessToken">Graph access token of the mailbox</param>
    /// <param name="internetMessageId">The stored Message-ID; a value the rule does not accept gives not found without a request</param>
    /// <param name="cancellationToken">Cancels the request</param>
    Task<GraphWebLinkLookup> FindWebLinkAsync(string accessToken, string internetMessageId, CancellationToken cancellationToken);
}
