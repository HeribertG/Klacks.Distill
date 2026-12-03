// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Microsoft.EntityFrameworkCore.Storage;

namespace Klacks.Distill.Api.Infrastructure.Persistence;

/// <summary>
/// One running action transaction over the database context of the scope; disposing it without a commit rolls it back.
/// </summary>
/// <param name="transaction">The database transaction</param>
public sealed class AssistantActionTransaction(IDbContextTransaction transaction) : IAssistantActionTransaction
{
    public Task CommitAsync(CancellationToken cancellationToken) => transaction.CommitAsync(cancellationToken);

    public ValueTask DisposeAsync() => transaction.DisposeAsync();
}
