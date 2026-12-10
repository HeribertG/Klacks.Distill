// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Services.Speech;

/// <summary>
/// One entry of the name list: the correct spelling of a name and the ways the speech recognition mishears it.
/// </summary>
/// <param name="Term">The name as it is written</param>
/// <param name="Mishearings">Words or phrases the recognition writes instead; each is replaced by the term as a whole word only</param>
/// <param name="Languages">The languages of the speech in which the mishearings apply; null for every language (a mishearing that is
/// a real word in one language is limited to the others)</param>
public sealed record SpeechGlossaryRule(string Term, IReadOnlyList<string> Mishearings, IReadOnlySet<string>? Languages = null)
{
    public bool AppliesTo(string language) => Languages is null || Languages.Contains(language);
}
