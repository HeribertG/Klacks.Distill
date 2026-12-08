// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The one shape of a browser-extension origin the vault accepts: <c>chrome-extension://</c> followed by exactly 32 letters a to p (the
/// form Chrome and Edge give every extension id), nothing before or after. A web page can never send such an <c>Origin</c> header, so
/// the pairing route and the device token are bound to it.
/// </summary>
public static partial class ExtensionOriginRule
{
    /// <param name="origin">The value of the request's <c>Origin</c> header, or null</param>
    public static bool IsExtensionOrigin(string? origin) => origin is not null && Pattern().IsMatch(origin);

    [GeneratedRegex(@"\Achrome-extension://[a-p]{32}\z", RegexOptions.CultureInvariant)]
    private static partial Regex Pattern();
}
