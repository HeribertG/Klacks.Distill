// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Mail;
using MimeKit;

namespace Klacks.Distill.Tests.Tools;

/// <summary>
/// The owner-run offline inspection of the supervised provider checks (design 11.3, C1/C2; coordinator decision I1). The owner saves
/// the source of one mail on his machine and runs <see cref="Inspect"/> with the test run parameter <c>mailFile</c> (the path) and,
/// optionally, <c>host</c> (the IMAP host, display only), <c>candidateAuthServId</c> (an authserv-id, or <see cref="IdLess"/> for
/// Microsoft's form), <c>candidateArcId</c>, <c>candidateCompAuthReason</c>, <c>candidateAbsentHeaders</c> and
/// <c>candidateAccountDomains</c> (comma lists, lower-cased; a row to try, never shipped; the account domains are shown as the row's
/// scope and not checked against an address). It prints parsed tokens only, through <see cref="MailAuthenticationReport"/>, and last
/// the line of known path-marker headers (names only, an AuthAs value only as a known token) for the delivery-path check of Task 16
/// gate (d); no database, no secret, no network. Explicit: it never runs in the suite.
/// </summary>
[TestFixture]
public class MailAuthenticationFileInspection
{
    public const string IdLess = "idless";

    private const string MailFileParameter = "mailFile";
    private const string HostParameter = "host";
    private const string AuthServIdParameter = "candidateAuthServId";
    private const string ArcIdParameter = "candidateArcId";
    private const string CompAuthReasonParameter = "candidateCompAuthReason";
    private const string AbsentHeadersParameter = "candidateAbsentHeaders";
    private const string AccountDomainsParameter = "candidateAccountDomains";
    private const char ListSeparator = ',';
    private const string CandidateLabel = "candidate";
    private const string NoHost = "-";

    [Test]
    [Explicit("Owner-run offline inspection of one exported mail; never part of the suite.")]
    public void Inspect()
    {
        var path = TestContext.Parameters[MailFileParameter];
        Assert.That(path, Is.Not.Null.And.Not.Empty, "Give the test run parameter mailFile.");
        var mail = MimeMessage.Load(path!);
        foreach (var line in Lines(
            mail, TestContext.Parameters[HostParameter] ?? NoHost, TestContext.Parameters[AuthServIdParameter],
            TestContext.Parameters[ArcIdParameter], TestContext.Parameters[CompAuthReasonParameter],
            TestContext.Parameters[AbsentHeadersParameter], TestContext.Parameters[AccountDomainsParameter]))
        {
            TestContext.Out.WriteLine(line);
        }
    }

    internal static IReadOnlyList<string> Lines(
        MimeMessage mail, string host, string? candidateAuthServId, string? candidateArcId, string? candidateCompAuthReason,
        string? candidateAbsentHeaders = null, string? candidateAccountDomains = null)
    {
        var row = candidateAuthServId is null
            ? null
            : new TrustedVerdictProvider(
                host, string.Equals(candidateAuthServId, IdLess, StringComparison.OrdinalIgnoreCase) ? null : candidateAuthServId.ToLowerInvariant(),
                candidateArcId?.ToLowerInvariant(), candidateCompAuthReason, CandidateLabel,
                LowerCaseList(candidateAccountDomains), LowerCaseList(candidateAbsentHeaders));
        var lines = MailAuthenticationReport.Lines(host, row, [new MailAuthenticationSample(true, MailAuthenticationFactsReader.Read(mail.Headers))]);
        return [.. lines, MailAuthenticationReport.MarkerLine(mail.Headers.Select(header => KeyValuePair.Create(header.Field, header.Value)))];
    }

    private static IReadOnlyList<string>? LowerCaseList(string? commaList)
    {
        var entries = (commaList ?? string.Empty)
            .Split(ListSeparator, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(entry => entry.ToLowerInvariant())
            .ToList();
        return entries.Count == 0 ? null : entries;
    }
}
