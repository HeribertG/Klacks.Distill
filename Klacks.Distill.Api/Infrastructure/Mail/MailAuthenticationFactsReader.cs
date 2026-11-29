// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using MimeKit;
using MimeKit.Cryptography;

namespace Klacks.Distill.Api.Infrastructure.Mail;

/// <summary>
/// The only place that reads the Authentication-Results and ARC-Authentication-Results headers. It turns them, in header order, into
/// <see cref="MailAuthenticationFacts"/>: plain, normalised facts and nothing of the raw value. At most
/// <see cref="ImapDefaults.MaxAuthenticationResultsFields"/> fields of each kind are read; more set the flag. A field that does not
/// parse, or parses to neither an authserv-id nor a method, is kept as unparsed, so the rule can fail closed on it.
/// </summary>
internal static partial class MailAuthenticationFactsReader
{
    private const char AddressSeparator = '@';

    internal static MailAuthenticationFacts Read(HeaderList headers)
    {
        var fromDomains = new List<string?>();
        var fields = new List<AuthenticationResultsFact>();
        var arcIds = new List<string?>();
        var tooMany = false;
        foreach (var header in headers)
        {
            switch (header.Id)
            {
                case HeaderId.From:
                    fromDomains.AddRange(FromDomainsOf(header));
                    break;
                case HeaderId.AuthenticationResults when fields.Count < ImapDefaults.MaxAuthenticationResultsFields:
                    fields.Add(FieldOf(header.RawValue));
                    break;
                case HeaderId.ArcAuthenticationResults when arcIds.Count < ImapDefaults.MaxAuthenticationResultsFields:
                    arcIds.Add(AuthenticationResults.TryParse(header.RawValue, out var arc) ? Lower(arc.AuthenticationServiceIdentifier) : null);
                    break;
                case HeaderId.AuthenticationResults or HeaderId.ArcAuthenticationResults:
                    tooMany = true;
                    break;
            }
        }

        var headerNames = headers.Select(header => header.Field.ToLowerInvariant()).ToHashSet(StringComparer.Ordinal);
        return new MailAuthenticationFacts(fromDomains, fields, arcIds, tooMany, headerNames);
    }

    private static IEnumerable<string?> FromDomainsOf(Header header) =>
        InternetAddressList.TryParse(ParserOptions.Default, header.RawValue, out var list) && list.Mailboxes.Any()
            ? list.Mailboxes.Select(mailbox => MailDomain.Normalize(mailbox.Domain)).ToList()
            : [null];

    private static AuthenticationResultsFact FieldOf(byte[] rawValue)
    {
        if (!AuthenticationResults.TryParse(rawValue, out var parsed))
        {
            return AuthenticationResultsFact.Unparsed;
        }

        var methods = parsed.Results.Select(MethodOf).ToList();
        var authServId = Lower(parsed.AuthenticationServiceIdentifier);
        return authServId is null && methods.Count == 0 ? AuthenticationResultsFact.Unparsed : new AuthenticationResultsFact(true, authServId, methods);
    }

    private static AuthenticationMethodFact MethodOf(AuthenticationMethodResult result) => new(
        result.Method.ToLowerInvariant(),
        (result.Result ?? string.Empty).ToLowerInvariant(),
        MailDomain.Normalize(HeaderProperty(result, AuthenticationResultsTokens.FromProperty)),
        MailDomain.Normalize(HeaderProperty(result, AuthenticationResultsTokens.DomainProperty)),
        MailDomain.Normalize(DomainOfIdentity(HeaderProperty(result, AuthenticationResultsTokens.IdentityProperty))),
        result.Reason is { } reason && reason.Length <= ImapDefaults.MaxReasonTokenLength && ReasonToken().IsMatch(reason) ? reason : null);

    private static string? HeaderProperty(AuthenticationMethodResult result, string property) =>
        result.Properties.FirstOrDefault(candidate =>
            string.Equals(candidate.PropertyType, AuthenticationResultsTokens.HeaderPropertyType, StringComparison.OrdinalIgnoreCase)
            && string.Equals(candidate.Property, property, StringComparison.OrdinalIgnoreCase))?.Value;

    private static string? DomainOfIdentity(string? identity) =>
        identity is null ? null : identity[(identity.LastIndexOf(AddressSeparator) + 1)..];

    private static string? Lower(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim().ToLowerInvariant();

    [GeneratedRegex(@"\A[0-9A-Za-z]+\z", RegexOptions.CultureInvariant)]
    private static partial Regex ReasonToken();
}
