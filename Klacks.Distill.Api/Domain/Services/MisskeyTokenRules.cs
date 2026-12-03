// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The shape of an access token that MiAuth issues: 32 ASCII letters and digits. A token of any other shape is refused, so a
/// 16-character token of the web client's own session (full account access) can never be accepted from a server's answer.
/// </summary>
public static partial class MisskeyTokenRules
{
    [GeneratedRegex(@"\A[0-9A-Za-z]{32}\z", RegexOptions.CultureInvariant)]
    private static partial Regex Shape();

    public static bool IsToken([NotNullWhen(true)] string? value) => value is not null && Shape().IsMatch(value);
}
