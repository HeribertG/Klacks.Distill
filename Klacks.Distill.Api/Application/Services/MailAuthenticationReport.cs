// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.RegularExpressions;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The lines of the offline inspection: for each mail that claims a known service or that the owner chose, its From domains, every
/// field (topmost first) with its authserv-id, parsed flag and method=result pairs with header.from, header.d, the header.i domain and
/// the reason token, the ARC authserv-ids and the verdict under the given row (a candidate row or none); other mails are only counted.
/// Every value is printed only when it is a plain token (lower-case letters, digits, ".", "-", "_"; never "@", so no address can be
/// printed), otherwise as a placeholder.
/// </summary>
internal static partial class MailAuthenticationReport
{
    private const string Missing = "-";
    private const string Unusual = "(unusual value)";
    private const string ListSeparator = ", ";
    private const string Yes = "yes";
    private const string No = "no";
    private const string Header = "Mail authentication inspection (parsed facts only). Account host: {0}. Row: {1}.";
    private const string NoRow = "none";
    private const string MailLine = "Mail {0}: from domains {1}; chosen by the owner: {2}";
    private const string FieldLine = "  Field {0} (1 = topmost): authserv-id {1}, parsed {2}";
    private const string MethodLine = "    {0}={1} header.from={2} header.d={3} header.i-domain={4} reason={5}";
    private const string ArcLine = "  ARC authserv-ids: {0}";
    private const string TooManyLine = "  More fields than the reader keeps: yes";
    private const string VerdictLine = "  Verdict with the given row: {0}, claims a service: {1}";
    private const string SummaryLine = "Mails read: {0}, shown: {1}.";

    internal static IReadOnlyList<string> Lines(string imapHost, TrustedVerdictProvider? row, IReadOnlyList<MailAuthenticationSample> samples)
    {
        var lines = new List<string> { Format(Header, Safe(imapHost), row is null ? NoRow : Safe(row.AdmittedBy)) };
        var shown = 0;
        for (var index = 0; index < samples.Count; index++)
        {
            var sample = samples[index];
            if (ServiceDomainRule.Claimed(sample.Facts.FromDomains) is null && !sample.ChosenByOwner)
            {
                continue;
            }

            shown++;
            lines.Add(Format(MailLine, index + 1, Join(sample.Facts.FromDomains), sample.ChosenByOwner ? Yes : No));
            for (var field = 0; field < sample.Facts.Fields.Count; field++)
            {
                var fact = sample.Facts.Fields[field];
                lines.Add(Format(FieldLine, field + 1, Safe(fact.AuthServId), fact.Parsed ? Yes : No));
                lines.AddRange(fact.Methods.Select(method => Format(
                    MethodLine, Safe(method.Method), Safe(method.Result), Safe(method.HeaderFrom), Safe(method.HeaderD),
                    Safe(method.HeaderIdentityDomain), Safe(method.Reason))));
            }

            lines.Add(Format(ArcLine, sample.Facts.ArcAuthServIds.Count == 0 ? NoRow : Join(sample.Facts.ArcAuthServIds)));
            if (sample.Facts.TooManyFields)
            {
                lines.Add(TooManyLine);
            }

            var verdict = ServiceAuthenticityRule.Decide(row, sample.Facts);
            lines.Add(Format(VerdictLine, verdict.Authenticity, verdict.ClaimsService ? Yes : No));
        }

        lines.Add(Format(SummaryLine, samples.Count, shown));
        return lines;
    }

    private static string Join(IEnumerable<string?> values) => string.Join(ListSeparator, values.Select(Safe));

    private static string Safe(string? value) => value is null ? Missing : PlainToken().IsMatch(value) ? value : Unusual;

    private static string Format(string template, params object[] values) => string.Format(CultureInfo.InvariantCulture, template, values);

    [GeneratedRegex(@"\A[a-z0-9._-]{1,253}\z", RegexOptions.CultureInvariant)]
    private static partial Regex PlainToken();
}
