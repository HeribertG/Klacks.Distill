// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Application.Assistant.Resources;

/// <summary>
/// The result of explain_distill: the topic and the text Distill wrote about it. The text is Distill's own and does not pass the
/// masking dictionary.
/// </summary>
/// <param name="Topic">The topic name the model asked for</param>
/// <param name="Text">The knowledge nugget, in English</param>
public sealed record AssistantKnowledgeResult(string Topic, string Text)
{
    private const string Assignment = " = ";

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Topic)).Append(Assignment).Append(Topic);
        return true;
    }
}
