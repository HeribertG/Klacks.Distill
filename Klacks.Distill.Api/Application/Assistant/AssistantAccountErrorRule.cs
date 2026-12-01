// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;

namespace Klacks.Distill.Api.Application.Assistant;

/// <summary>
/// The last error of an account as the model may see it: only a plain code (letters and digits, starting with a letter, at most 64
/// characters, like <c>SlackRateLimited</c>), anything else becomes <see cref="OtherCode"/>. The stored value is written by Distill's
/// own code, but nothing that looks like text, an address or a message may reach a model through it.
/// </summary>
public static partial class AssistantAccountErrorRule
{
    public const string OtherCode = "Other";

    private const string CodePattern = @"^[A-Za-z][A-Za-z0-9]{0,63}\z";

    public static string? Normalize(string? lastError) =>
        string.IsNullOrWhiteSpace(lastError) ? null : CodeShape().IsMatch(lastError) ? lastError : OtherCode;

    [GeneratedRegex(CodePattern)]
    private static partial Regex CodeShape();
}
