// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Models;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The provider rows whose verdict Distill trusts (design D2/D3). Stage A ships none (Amendment A: no row before the supervised look
/// at real headers with the owner); the first test changes only together with a row admitted by its check (plan Task 16). Every row's
/// host is a host Distill itself proposes or uses, every shipped row names the account domains its check covered (one host serves
/// consumer and company accounts), every absent header and account domain is written in lower case, and a row is found by the account's host, case-insensitively and exactly, and its address domain.
/// </summary>
[TestFixture]
public class TrustedVerdictProvidersGuardTests
{
    [Test]
    public void No_provider_row_ships_before_its_supervised_check()
    {
        TrustedVerdictProviders.All.ShouldBeEmpty();
    }

    [Test]
    public void Every_row_names_a_known_host_its_check_and_no_host_twice()
    {
        var knownHosts = KnownMailProviders.All.Select(provider => provider.ImapHost).Append(MicrosoftMailboxDefaults.ImapHost).ToHashSet(StringComparer.Ordinal);

        TrustedVerdictProviders.All.ShouldAllBe(row => knownHosts.Contains(row.ImapHost) && !string.IsNullOrWhiteSpace(row.AdmittedBy));
        TrustedVerdictProviders.All.ShouldAllBe(row => row.AccountDomains != null && row.AccountDomains.Count > 0);
        TrustedVerdictProviders.All.Select(row => row.ImapHost).ShouldBeUnique();
    }

    [Test]
    public void Every_absent_header_and_account_domain_of_a_row_is_lower_case()
    {
        var entries = TrustedVerdictProviders.All
            .SelectMany(row => (row.AbsentHeaders ?? []).Concat(row.AccountDomains ?? []))
            .ToList();

        entries.ShouldAllBe(entry => entry == entry.ToLowerInvariant());
    }

    [Test]
    public void A_row_is_found_by_the_exact_host_in_any_case()
    {
        var gmail = new TrustedVerdictProvider("imap.gmail.com", "mx.google.com", "mx.google.com", null, "test");

        TrustedVerdictProviders.Find([gmail], " IMAP.Gmail.com ").ShouldBe(gmail);
        TrustedVerdictProviders.Find([gmail], "imap.gmail.com.evil.example").ShouldBeNull();
        TrustedVerdictProviders.Find([gmail], null).ShouldBeNull();
        TrustedVerdictProviders.Find([], "imap.gmail.com").ShouldBeNull();
    }

    [Test]
    public void A_row_limited_to_consumer_domains_is_not_found_for_a_company_account_on_the_same_host()
    {
        var consumer = new TrustedVerdictProvider(
            "outlook.office365.com", null, "mx.microsoft.com", "000", "test", AccountDomains: ["outlook.com", "hotmail.com"]);

        TrustedVerdictProviders.Find([consumer], "outlook.office365.com", "Me@Hotmail.com").ShouldBe(consumer);
        TrustedVerdictProviders.Find([consumer], "outlook.office365.com", "me@company.example").ShouldBeNull();
        TrustedVerdictProviders.Find([consumer], "outlook.office365.com", null).ShouldBeNull();
        TrustedVerdictProviders.Find([consumer], "outlook.office365.com", "no-address").ShouldBeNull();
    }
}
