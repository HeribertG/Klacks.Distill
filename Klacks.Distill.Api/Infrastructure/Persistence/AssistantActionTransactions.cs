// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;

namespace Klacks.Distill.Api.Infrastructure.Persistence;

/// <summary>
/// Opens an action transaction on the database context of the scope, which the narrow commands and the audit repository share, so the
/// change of an action and its audit entry commit together. Disposing without a commit rolls back.
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class AssistantActionTransactions(DistillDbContext context) : IAssistantActionTransactions
{
    public async Task<IAssistantActionTransaction> BeginAsync(CancellationToken cancellationToken) =>
        new AssistantActionTransaction(await context.Database.BeginTransactionAsync(cancellationToken));
}
