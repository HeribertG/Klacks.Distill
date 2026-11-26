// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Checks that a mailbox can be reached, logged into and its folder opened read-only, without reading any message.
/// A failure of the connection is a result, never an exception; only cancellation by the caller propagates.
/// </summary>
public interface ISourceConnectionTester
{
    Task<SourceConnectionTestResult> TestAsync(
        SourceAccount account, MailboxCredential credential, CancellationToken cancellationToken);
}
