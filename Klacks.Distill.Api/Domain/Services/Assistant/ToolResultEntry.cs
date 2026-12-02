// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Domain.Services.Assistant;

/// <summary>
/// One executed tool call as rendered into the tool-result block that is fed back to a model. The string form shows the skill name and
/// the external-content flag only, never the result text or the arguments.
/// </summary>
/// <param name="Name">Skill name the model called; escaped by the formatter like the result body</param>
/// <param name="Result">Result text; null renders the empty-result placeholder</param>
/// <param name="ContainsExternalContent">True when the result carries text authored outside this system (note texts, sender names, subjects)</param>
/// <param name="ArgumentSummary">The Distill-rendered arguments of the call, such as <c>(state=open)</c>; empty when the call had none or they are not shown</param>
public record ToolResultEntry(string Name, string? Result, bool ContainsExternalContent = false, string ArgumentSummary = "")
{
    private const string Assignment = " = ";
    private const string Separator = ", ";

    protected virtual bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Name)).Append(Assignment).Append(Name).Append(Separator);
        builder.Append(nameof(ContainsExternalContent)).Append(Assignment).Append(ContainsExternalContent);
        return true;
    }
}
