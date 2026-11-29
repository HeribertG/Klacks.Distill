// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// The raw Authentication-Results and ARC-Authentication-Results headers are read in exactly one file, the facts reader; no other
/// API file names them, in any letter case, so no raw header value can reach a log line, a stored column or a prompt by another path (design 11.1).
/// </summary>
[TestFixture]
public partial class AuthenticationHeaderGuardTests
{
    private const string ReaderFile = "MailAuthenticationFactsReader.cs";

    [Test]
    public void Only_the_facts_reader_names_the_authentication_headers()
    {
        var offenders = RepositoryPaths.ApiSourceFiles()
            .Where(path => !string.Equals(Path.GetFileName(path), ReaderFile, StringComparison.Ordinal)
                && HeaderReference().IsMatch(File.ReadAllText(path)))
            .Select(RepositoryPaths.Relative)
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [TestCase("\"Authentication-Results\"")]
    [TestCase("\"authentication-results\"")]
    [TestCase("\"arc-authentication-results\"")]
    [TestCase("HeaderId.AuthenticationResults")]
    [TestCase("authenticationresults.tryparse")]
    public void The_guard_finds_a_header_reference_in_any_case(string sample)
    {
        HeaderReference().IsMatch(sample).ShouldBeTrue();
    }

    [GeneratedRegex(
        @"HeaderId\.(Arc)?AuthenticationResults\b|\bAuthenticationResults\.(Try)?Parse\b|""(ARC-)?Authentication-Results""",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex HeaderReference();
}
