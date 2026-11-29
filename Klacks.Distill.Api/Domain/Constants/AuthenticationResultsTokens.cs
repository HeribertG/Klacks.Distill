// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Constants;

/// <summary>
/// The lower-case tokens of the Authentication-Results header (RFC 8601) and of DMARC policies (RFC 7489) that the service rule reads.
/// </summary>
public static class AuthenticationResultsTokens
{
    public const string DmarcMethod = "dmarc";
    public const string DkimMethod = "dkim";
    public const string ArcMethod = "arc";
    public const string CompAuthMethod = "compauth";
    public const string Pass = "pass";
    public const string Fail = "fail";
    public const string None = "none";
    public const string HeaderPropertyType = "header";
    public const string FromProperty = "from";
    public const string DomainProperty = "d";
    public const string IdentityProperty = "i";
    public const string QuarantinePolicy = "quarantine";
    public const string RejectPolicy = "reject";
    public const int FullPercent = 100;
}
