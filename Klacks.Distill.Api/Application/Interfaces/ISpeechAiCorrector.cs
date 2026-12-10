// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Asks the owner's default model to fix obvious mishearings of a recognised text. Null means "keep the text": no model, no budget, a
/// failure, the time limit, or an answer that moved too far from the text.
/// </summary>
public interface ISpeechAiCorrector
{
    /// <param name="text">The text after the name list</param>
    /// <param name="language">The language of the speech (de, en, fr or it)</param>
    /// <param name="terms">The terms of the name list (built-in and the owner's)</param>
    /// <param name="localOnlyNames">Sender and account names; sent only to a model that runs locally (nothing masked)</param>
    /// <param name="cancellationToken">Cancels the call</param>
    Task<string?> CorrectAsync(
        string text, string language, IReadOnlyList<string> terms, IReadOnlyList<string> localOnlyNames, CancellationToken cancellationToken);
}
