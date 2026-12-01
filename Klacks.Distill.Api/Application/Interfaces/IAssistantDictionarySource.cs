// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Resources;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// The values the local masking dictionary of the assistant is built from. It reads every reference that is still inside the retention
/// period, whether or not it is eligible for AI and whether or not the purge is on, so a name the owner types is masked even when it
/// comes from a source that is excluded from AI. The values only replace text on this machine and are never sent to a model. It is
/// kept apart from <see cref="IAssistantReadRepository"/> on purpose: no skill may be given this interface.
/// </summary>
public interface IAssistantDictionarySource
{
    /// <param name="maxNames">How many distinct sender names and addresses at most, newest first</param>
    /// <param name="cancellationToken">Cancels the read</param>
    Task<AssistantDictionaryValues> ListDictionaryValuesAsync(int maxNames, CancellationToken cancellationToken);
}
