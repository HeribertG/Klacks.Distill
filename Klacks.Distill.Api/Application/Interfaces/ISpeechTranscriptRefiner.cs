// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Improves a recognised text before it reaches the owner: the name list always, the local cleanup when it is asked for, and the AI
/// correction when it is asked for and the cleanup gave nothing.
/// </summary>
public interface ISpeechTranscriptRefiner
{
    /// <param name="text">The cleaned text of the recognition</param>
    /// <param name="language">The language of the speech (de, en, fr or it)</param>
    /// <param name="correct">True when the AI correction is asked for and switched on</param>
    /// <param name="cleanup">True when the local cleanup is asked for and switched on</param>
    /// <param name="cancellationToken">Cancels the work; the caller's cancellation is passed on</param>
    Task<RefinedTranscript> RefineAsync(string text, string language, bool correct, bool cleanup, CancellationToken cancellationToken);
}
