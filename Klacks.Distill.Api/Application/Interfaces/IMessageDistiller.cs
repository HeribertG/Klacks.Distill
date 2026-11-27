// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

public interface IMessageDistiller
{
    Task<DistillOutcome> DistillAsync(
        ConfiguredLlm llm, SourceAccount account, MessageRef messageRef, SourceMessage message, string noteLanguage,
        CancellationToken cancellationToken);
}
