// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Speaks one sentence of an answer with the local voice. The text is passed on after preparation and never stored or logged.
/// </summary>
/// <param name="Text">One sentence as the page shows it, at most <see cref="Constants.SpeechSynthesisRules.MaxTextChars"/> characters</param>
/// <param name="Language">The language of the text, one of <see cref="Constants.SpeechRules.Languages"/></param>
public sealed record SynthesizeSpeechCommand(string Text, string Language) : IRequest<SpeechSynthesisResult>
{
    public override string ToString() => $"{nameof(SynthesizeSpeechCommand)} {{ Language = {Language} }}";
}
