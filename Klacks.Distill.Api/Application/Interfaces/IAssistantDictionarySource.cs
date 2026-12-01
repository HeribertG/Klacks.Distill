// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Resources;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// The values the local masking dictionary of the assistant is built from. It reads every reference the read side can still show to a
/// model (received inside the retention period, with a live note, or failed or bulk; with the purge off, all of them), whether or not
/// the reference is eligible for AI, so a name the owner types is masked even when it comes from a source that is excluded from AI. The
/// values only replace text on this machine and are never sent to a model. It is kept apart from <see cref="IAssistantReadRepository"/>
/// on purpose: no skill may be given this interface.
/// </summary>
public interface IAssistantDictionarySource
{
    /// <param name="maxNames">How many distinct sender names and addresses at most, newest first</param>
    /// <param name="cancellationToken">Cancels the read</param>
    Task<AssistantDictionaryValues> ListDictionaryValuesAsync(int maxNames, CancellationToken cancellationToken);
}
