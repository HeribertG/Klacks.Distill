// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;

namespace Klacks.Distill.Api.Application.Options;

/// <summary>
/// Settings of the Microsoft sign-in (device code flow of a public client, no secret). Without a usable client id no request goes
/// to Microsoft. The tenant is placed into the path of Microsoft's address, so only plain names and ids are accepted; a name made only of dots or holding two dots in a row would be a path segment and is refused.
/// </summary>
public sealed partial class MicrosoftSignInOptions
{
    public const string SectionName = "MicrosoftSignIn";
    public const string DefaultTenant = "common";

    public string ClientId { get; set; } = string.Empty;

    public string Tenant { get; set; } = DefaultTenant;

    /// <summary>
    /// True when the client id and the tenant are both set and contain only characters that cannot change a URL or a form field.
    /// </summary>
    public bool IsConfigured => ClientIdPattern().IsMatch(ClientId) && TenantPattern().IsMatch(Tenant);

    /// <summary>
    /// True when the candidate may be used as a client id: the same rule as <see cref="IsConfigured"/> applies to the id.
    /// </summary>
    /// <param name="candidate">The id to judge; null is never valid</param>
    public static bool IsValidClientId(string? candidate) => candidate is not null && ClientIdPattern().IsMatch(candidate);

    [GeneratedRegex(@"\A[A-Za-z0-9-]{1,100}\z")]
    private static partial Regex ClientIdPattern();

    [GeneratedRegex(@"\A(?!\.+\z)(?!.*\.\.)[A-Za-z0-9.-]{1,100}\z")]
    private static partial Regex TenantPattern();
}
