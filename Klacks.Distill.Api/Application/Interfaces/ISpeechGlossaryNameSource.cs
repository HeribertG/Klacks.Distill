// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// The names the name list takes by itself, for the AI correction with a local model only (never sent to a cloud model): the display names of the accounts whose messages may reach a
/// model and the most frequent sender names of recent messages that may reach a model (never a message excluded from AI, never an
/// account in notify-only mode, never a bot). The names are untrusted text and are never used to rewrite a text without the model.
/// </summary>
public interface ISpeechGlossaryNameSource
{
    /// <param name="maxSenderNames">How many sender names at most, the most frequent first</param>
    /// <param name="cancellationToken">Cancels the read</param>
    Task<IReadOnlyList<string>> ListLocalModelNamesAsync(int maxSenderNames, CancellationToken cancellationToken);
}
