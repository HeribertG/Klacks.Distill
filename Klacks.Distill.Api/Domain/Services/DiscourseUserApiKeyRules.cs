// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The shapes of the values of a Discourse user API key authorisation. A key and a client id are 32 lower-case hex characters; a
/// device code is 64; a user code is two groups of four characters of the Discourse alphabet (no I, O, 0 or 1) joined by a dash; a
/// request token of the activation link is 8 URL-safe characters. A value of any other shape is refused, so nothing a forum answers
/// can be stored, shown or put into a link unless it has its shape.
/// </summary>
public static partial class DiscourseUserApiKeyRules
{
    [GeneratedRegex(@"\A[0-9a-f]{32}\z", RegexOptions.CultureInvariant)]
    private static partial Regex Hex32();

    [GeneratedRegex(@"\A[0-9a-f]{64}\z", RegexOptions.CultureInvariant)]
    private static partial Regex Hex64();

    [GeneratedRegex(@"\A[A-HJ-NP-Z2-9]{4}-[A-HJ-NP-Z2-9]{4}\z", RegexOptions.CultureInvariant)]
    private static partial Regex UserCode();

    [GeneratedRegex(@"\A[-_A-Za-z0-9]{8}\z", RegexOptions.CultureInvariant)]
    private static partial Regex RequestToken();

    public static bool IsKey([NotNullWhen(true)] string? value) => value is not null && Hex32().IsMatch(value);

    public static bool IsClientId([NotNullWhen(true)] string? value) => value is not null && Hex32().IsMatch(value);

    public static bool IsDeviceCode([NotNullWhen(true)] string? value) => value is not null && Hex64().IsMatch(value);

    public static bool IsUserCode([NotNullWhen(true)] string? value) => value is not null && UserCode().IsMatch(value);

    public static bool IsRequestToken([NotNullWhen(true)] string? value) => value is not null && RequestToken().IsMatch(value);
}
