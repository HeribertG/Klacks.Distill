// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Application.Assistant.Greeting;

/// <summary>
/// The answer of the start greeting route. <see cref="Text"/> is set only when the model worded the greeting; with a template the UI
/// builds the text from <see cref="Daypart"/>, <see cref="Kind"/> and <see cref="Facts"/>. A short greeting carries no facts (all zero).
/// The string form never shows the text.
/// </summary>
/// <param name="Kind">The first greeting of the installation day (Full) or a further one (Short)</param>
/// <param name="Source">Model or Template</param>
/// <param name="Text">The model's greeting, validated; null for a template</param>
/// <param name="Daypart">Morning, Afternoon or Evening in the installation's time zone</param>
/// <param name="Facts">The numbers of a full greeting</param>
/// <param name="FallbackReason">Why a full greeting is a template although the model was allowed; null otherwise</param>
/// <param name="Tokens">What the greeting was charged to the daily budget</param>
/// <param name="Day">The installation day the kind was decided for</param>
public sealed record StartGreetingResult(
    StartGreetingKind Kind,
    StartGreetingSource Source,
    string? Text,
    StartGreetingDaypart Daypart,
    StartGreetingFacts Facts,
    StartGreetingFallbackReason? FallbackReason,
    StartGreetingTokens Tokens,
    DateOnly Day)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Kind)).Append(" = ").Append(Kind).Append(", ");
        builder.Append(nameof(Source)).Append(" = ").Append(Source);
        return true;
    }
}
