// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.SetupPlaybooks;

/// <summary>
/// One text of a setup playbook in its four languages. An unknown language reads English, the language of the assistant's knowledge.
/// </summary>
/// <param name="De">The German text</param>
/// <param name="En">The English text</param>
/// <param name="Fr">The French text</param>
/// <param name="It">The Italian text</param>
public sealed record SetupPlaybookText(string De, string En, string Fr, string It)
{
    public string In(string? language) => language switch
    {
        SetupPlaybookLanguages.German => De,
        SetupPlaybookLanguages.French => Fr,
        SetupPlaybookLanguages.Italian => It,
        _ => En,
    };
}
