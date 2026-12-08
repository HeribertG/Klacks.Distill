// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Graph;

/// <summary>
/// One copy of a mail in the mailbox as the Graph message lookup answered it.
/// </summary>
/// <param name="WebLink">The copy's Outlook web address</param>
/// <param name="ParentFolderId">The id of the folder the copy lies in, or null when Graph did not give one</param>
/// <param name="ReceivedUtc">When the copy arrived in the mailbox, or null when Graph did not give a readable time</param>
internal sealed record GraphMailCopy(string WebLink, string? ParentFolderId, DateTimeOffset? ReceivedUtc = null);
