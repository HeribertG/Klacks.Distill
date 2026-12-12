// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Asks the local cleanup service to clean a dictated German text (fillers, repetitions, self-corrections, punctuation). Null means
/// "keep the text": no service configured, another language, no budget, a failure, the time limit, or an answer the guard refused.
/// </summary>
public interface ISpeechCleaner
{
    /// <param name="text">The text after the name list</param>
    /// <param name="language">The language of the speech (de, en, fr or it); only German is cleaned</param>
    /// <param name="terms">The terms of the name list (built-in and the owner's)</param>
    /// <param name="cancellationToken">Cancels the call</param>
    Task<string?> CleanAsync(string text, string language, IReadOnlyList<string> terms, CancellationToken cancellationToken);
}
