// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

public interface IBulkRelevanceChecker
{
    Task<BulkCheckOutcome> CheckAsync(
        ConfiguredLlm llm, SourceAccount account, MessageRef messageRef, SourceMessage message, CancellationToken cancellationToken);
}
