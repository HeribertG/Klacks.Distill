// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Opens the one database transaction in which an action writes its change and its audit entry, so either both are stored or neither.
/// </summary>
public interface IAssistantActionTransactions
{
    Task<IAssistantActionTransaction> BeginAsync(CancellationToken cancellationToken);
}
