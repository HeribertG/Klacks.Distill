// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The shape of a MiAuth session id that Distill generates: a lower-case UUID version 4. Only such a value is put into the consent
/// address and into the path of the check route, so nothing else can reach them.
/// </summary>
public static partial class MisskeySession
{
    [GeneratedRegex(@"\A[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}\z", RegexOptions.CultureInvariant)]
    private static partial Regex Shape();

    public static bool IsSession([NotNullWhen(true)] string? value) => value is not null && Shape().IsMatch(value);
}
