// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// Decides from the own mail provider's verdict whether a mail that claims a known service is genuine, a forgery or unverifiable
/// (design D2 to D7). Only the topmost Authentication-Results field counts, and only when it is in the provider row's form and no
/// other field is in that form or unparseable (RFC 8601 sections 4.1, 5, 7.1). Verified: an aligned DMARC pass for the single From
/// domain together with a DKIM pass in the same field whose header.d (or, when the field gives no header.d, the header.i domain, which
/// RFC 6376 keeps within d) belongs to the service, so a DMARC pass carried by SPF alone never counts; or without any DMARC result an
/// aligned DKIM pass by header.d; either only with no ARC sign other than the provider's own set, as for Failed. Failed: a DMARC fail
/// for that domain under an enforcing, reviewed policy, with no DKIM result for the service at all, no ARC sign other than the provider's own set and the row's extra
/// condition; the most specific reviewed policy for the From domain applies. Everything else is None. A fixed rule: no model is asked, nothing is looked up.
/// </summary>
public static class ServiceAuthenticityRule
{
    /// <param name="provider">The row of the account's IMAP host, or null when the host has none</param>
    /// <param name="facts">The facts the reader took from the mail's headers</param>
    public static ServiceVerdict Decide(TrustedVerdictProvider? provider, MailAuthenticationFacts facts)
    {
        var service = ServiceDomainRule.Claimed(facts.FromDomains);
        if (service is null)
        {
            return ServiceVerdict.None;
        }

        if (facts.FromDomains.Count != 1 || facts.FromDomains[0] is not { } from
            || provider is null || facts.TooManyFields || facts.Fields.Count == 0)
        {
            return ServiceVerdict.Unverified;
        }

        if (provider.AbsentHeaders is { Count: > 0 } absent
            && (facts.HeaderNames is not { } names
                || absent.Any(name => names.Any(present => string.Equals(present, name, StringComparison.OrdinalIgnoreCase)))))
        {
            return ServiceVerdict.Unverified;
        }

        var top = facts.Fields[0];
        if (!top.Parsed || !IsProviders(provider, top) || facts.Fields.Skip(1).Any(field => !field.Parsed || IsProviders(provider, field)))
        {
            return ServiceVerdict.Unverified;
        }

        var dmarc = top.Methods.Where(method => method.Method == AuthenticationResultsTokens.DmarcMethod).ToList();
        if (dmarc.Any(method => method.Result == AuthenticationResultsTokens.Pass) && dmarc.Any(method => method.Result == AuthenticationResultsTokens.Fail))
        {
            return ServiceVerdict.Unverified;
        }

        if (dmarc.Any(method => method.Result == AuthenticationResultsTokens.Pass && method.HeaderFrom == from))
        {
            return HasServiceDkimPass(top, service) && NoForeignArc(provider, facts, top)
                ? ServiceVerdict.Verified(service.Key)
                : ServiceVerdict.Unverified;
        }

        if (dmarc.Count == 0)
        {
            return top.Methods.Any(method => method.Method == AuthenticationResultsTokens.DkimMethod
                    && method.Result == AuthenticationResultsTokens.Pass
                    && ServiceDomainRule.Belongs(method.HeaderD, service.ProvingDomains))
                && NoForeignArc(provider, facts, top)
                ? ServiceVerdict.Verified(service.Key)
                : ServiceVerdict.Unverified;
        }

        return dmarc.Any(method => method.Result == AuthenticationResultsTokens.Fail && method.HeaderFrom == from)
            && FailureIsUnambiguous(provider, facts, top, service, from)
                ? ServiceVerdict.Failed(service.Key)
                : ServiceVerdict.Unverified;
    }

    /// <summary>
    /// Whether the reviewed policy makes failing mail from <paramref name="from"/> suspicious by the service's own wish: <c>p</c> for
    /// the domain itself, <c>sp</c> for a sub-domain, <c>quarantine</c> or <c>reject</c>, for all mail (RFC 7489 section 6.3).
    /// </summary>
    public static bool IsEnforcing(EnforcingDmarcPolicy policy, string from)
    {
        var applying = string.Equals(from, policy.Domain, StringComparison.Ordinal) ? policy.Policy : policy.SubdomainPolicy;
        return policy.Percent == AuthenticationResultsTokens.FullPercent
            && (applying == AuthenticationResultsTokens.QuarantinePolicy || applying == AuthenticationResultsTokens.RejectPolicy);
    }

    /// <summary>
    /// The reviewed policy that applies to <paramref name="from"/>: of the policies whose domain it belongs to, the most specific one
    /// (the longest domain), whatever the order of the list (RFC 7489 section 6.6.3).
    /// </summary>
    public static EnforcingDmarcPolicy? PolicyFor(KnownService service, string from) =>
        service.EnforcingPolicies
            .Where(candidate => ServiceDomainRule.Belongs(from, [candidate.Domain]))
            .MaxBy(candidate => candidate.Domain.Length);

    private static bool HasServiceDkimPass(AuthenticationResultsFact top, KnownService service) =>
        top.Methods.Any(method => method.Method == AuthenticationResultsTokens.DkimMethod
            && method.Result == AuthenticationResultsTokens.Pass
            && ServiceDomainRule.Belongs(method.HeaderD ?? method.HeaderIdentityDomain, service.ProvingDomains));

    private static bool IsProviders(TrustedVerdictProvider provider, AuthenticationResultsFact field) =>
        provider.AuthServId is { } authServId
            ? string.Equals(field.AuthServId, authServId, StringComparison.OrdinalIgnoreCase)
            : field.AuthServId is null && field.Methods.Count > 0;

    private static bool FailureIsUnambiguous(
        TrustedVerdictProvider provider, MailAuthenticationFacts facts, AuthenticationResultsFact top, KnownService service, string from)
    {
        var policy = PolicyFor(service, from);
        var noServiceDkim = !top.Methods.Any(method => method.Method == AuthenticationResultsTokens.DkimMethod
            && (ServiceDomainRule.Belongs(method.HeaderD, service.ProvingDomains)
                || ServiceDomainRule.Belongs(method.HeaderIdentityDomain, service.ProvingDomains)));
        var extraConditionHolds = provider.FailRequiresCompAuthFailReason is not { } reason
            || top.Methods.Any(method => method.Method == AuthenticationResultsTokens.CompAuthMethod
                && method.Result == AuthenticationResultsTokens.Fail
                && string.Equals(method.Reason, reason, StringComparison.Ordinal));
        return policy is not null && IsEnforcing(policy, from) && noServiceDkim && NoForeignArc(provider, facts, top) && extraConditionHolds;
    }

    /// <summary>
    /// Whether no intermediary signed the mail: the trusted field gives no <c>arc</c> result other than <c>none</c>, and every ARC set
    /// is the provider's own (a row without an own ARC set accepts none; an unparseable set never counts as own).
    /// </summary>
    private static bool NoForeignArc(TrustedVerdictProvider provider, MailAuthenticationFacts facts, AuthenticationResultsFact top) =>
        !top.Methods.Any(method => method.Method == AuthenticationResultsTokens.ArcMethod && method.Result != AuthenticationResultsTokens.None)
        && facts.ArcAuthServIds.All(arcId =>
            provider.OwnArcAuthServId is { } own && string.Equals(arcId, own, StringComparison.OrdinalIgnoreCase));
}
