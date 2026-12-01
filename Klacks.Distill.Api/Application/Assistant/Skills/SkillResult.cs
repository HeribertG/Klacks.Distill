// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Application.Assistant.Skills;

/// <summary>
/// The outcome of one skill call.
/// </summary>
/// <remarks>The string form shows the flags only: the data carries note text, the error code is addressed to the model.</remarks>
/// <param name="Success">True when the skill ran and produced data</param>
/// <param name="Data">The result object; its string values are processed field by field before the model sees them</param>
/// <param name="ErrorCode">A short code addressed to the model when the skill did not succeed; never an exception message</param>
/// <param name="ContainsExternalContent">True when the data carries text authored outside this system (note texts, sender names, subjects)</param>
/// <param name="IsDistillAuthored">True when the data was written by Distill itself (knowledge nuggets) and must not pass the pseudonym dictionary</param>
public sealed record SkillResult(
    bool Success,
    object? Data,
    string? ErrorCode,
    bool ContainsExternalContent,
    bool IsDistillAuthored)
{
    private const string Assignment = " = ";
    private const string Separator = ", ";

    public static SkillResult Ok(object? data, bool containsExternalContent = false, bool isDistillAuthored = false) =>
        new(true, data, null, containsExternalContent, isDistillAuthored);

    public static SkillResult Failure(string errorCode) =>
        new(false, null, errorCode, false, false);

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Success)).Append(Assignment).Append(Success).Append(Separator);
        builder.Append(nameof(ContainsExternalContent)).Append(Assignment).Append(ContainsExternalContent).Append(Separator);
        builder.Append(nameof(IsDistillAuthored)).Append(Assignment).Append(IsDistillAuthored);
        return true;
    }
}
