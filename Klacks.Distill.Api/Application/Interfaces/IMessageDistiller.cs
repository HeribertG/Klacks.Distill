// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

public interface IMessageDistiller
{
    /// <param name="briefingSentence">True when the owner lets the distiller write the briefing sentence of the note</param>
    /// <param name="aiExcludedExternalIds">External ids of the account's references excluded from AI; a context line with one of them
    /// makes the distiller refuse the message</param>
    Task<DistillOutcome> DistillAsync(
        ConfiguredLlm llm, SourceAccount account, MessageRef messageRef, SourceMessage message, string noteLanguage,
        bool briefingSentence, IReadOnlySet<string> aiExcludedExternalIds, CancellationToken cancellationToken);
}
