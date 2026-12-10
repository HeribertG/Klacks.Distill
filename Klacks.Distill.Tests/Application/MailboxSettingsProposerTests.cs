// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Tests.Architecture;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class MailboxSettingsProposerTests
{
    private const string SmokeSetupScript = "smoke-setup.ps1";
    private const int MaxHostNameLength = 253;
    private const int FullWidthLatinSmallG = 0xFF47;
    private const string ScriptPatternAssignment = "$microsoftConsumerDomainPattern = '";

    [TestCase("anna@outlook.com")]
    [TestCase("anna@outlook.de")]
    [TestCase("anna@outlook.fr")]
    [TestCase("anna@outlook.com.au")]
    [TestCase("anna@outlook.co.th")]
    [TestCase("anna@hotmail.com")]
    [TestCase("anna@hotmail.de")]
    [TestCase("anna@hotmail.co.uk")]
    [TestCase("anna@hotmail.com.au")]
    [TestCase("anna@live.com")]
    [TestCase("anna@live.co.uk")]
    [TestCase("anna@live.nl")]
    [TestCase("anna@msn.com")]
    [TestCase("Anna@Outlook.COM")]
    [TestCase("anna@outlook.com.")]
    public void A_microsoft_consumer_address_leads_to_the_microsoft_sign_in_without_a_server(string address)
    {
        var proposal = MailboxSettingsProposer.Propose(address, microsoftSignInConfigured: true)!;

        proposal.Kind.ShouldBe(MailboxProposalKind.Microsoft);
        proposal.Source.ShouldBe(MailboxProposalSource.KnownProvider);
        proposal.Host.ShouldBeNull();
        proposal.Port.ShouldBeNull();
        proposal.UseSsl.ShouldBeNull();
        proposal.UserName.ShouldBe(address);
        proposal.MicrosoftSignInConfigured.ShouldBeTrue();
    }

    [TestCase("anna@hotmail.com.evil.example")]
    [TestCase("anna@nothotmail.com")]
    [TestCase("anna@xoutlook.com")]
    [TestCase("anna@outlook.example")]
    [TestCase("anna@outlook.com.evil.ch")]
    [TestCase("anna@hotmail.comm")]
    [TestCase("anna@live.com.au.example.org")]
    [TestCase("anna@mail.outlook.com")]
    [TestCase("anna@outlook-com.de")]
    [TestCase("anna@windowslive.com")]
    public void A_look_alike_of_a_microsoft_domain_is_never_sent_to_the_microsoft_sign_in(string address)
    {
        var proposal = MailboxSettingsProposer.Propose(address, microsoftSignInConfigured: true)!;

        proposal.Kind.ShouldBe(MailboxProposalKind.Imap);
        proposal.Source.ShouldBe(MailboxProposalSource.Derived);
    }

    [Test]
    public void The_microsoft_pattern_is_the_one_the_setup_script_uses()
    {
        var scriptPath = Path.Combine(Directory.GetParent(RepositoryPaths.ApiRoot())!.FullName, "scripts", SmokeSetupScript);
        var line = File.ReadLines(scriptPath).Single(text => text.StartsWith(ScriptPatternAssignment, StringComparison.Ordinal));
        var scriptPattern = line[ScriptPatternAssignment.Length..line.LastIndexOf('\'')];

        scriptPattern.ShouldBe(MailboxProposalDefaults.MicrosoftConsumerDomainPattern);
    }

    [Test]
    public void The_microsoft_configuration_flag_is_passed_through()
    {
        MailboxSettingsProposer.Propose("anna@outlook.com", microsoftSignInConfigured: false)!.MicrosoftSignInConfigured.ShouldBeFalse();
        MailboxSettingsProposer.Propose("anna@gmail.com", microsoftSignInConfigured: true)!.MicrosoftSignInConfigured.ShouldBeTrue();
    }

    [TestCase("anna@gmail.com", "imap.gmail.com", true)]
    [TestCase("ANNA@GMAIL.COM", "imap.gmail.com", true)]
    [TestCase("anna@googlemail.com", "imap.gmail.com", true)]
    [TestCase("anna@yahoo.co.uk", "imap.mail.yahoo.com", true)]
    [TestCase("anna@icloud.com", "imap.mail.me.com", true)]
    [TestCase("anna@me.com", "imap.mail.me.com", true)]
    [TestCase("anna@gmx.ch", "imap.gmx.net", false)]
    [TestCase("anna@gmx.de", "imap.gmx.net", false)]
    [TestCase("anna@web.de", "imap.web.de", false)]
    [TestCase("anna@bluewin.ch", "imaps.bluewin.ch", false)]
    [TestCase("anna@t-online.de", "secureimap.t-online.de", true)]
    [TestCase("anna@posteo.de", "posteo.de", true)]
    [TestCase("anna@mailbox.org", "imap.mailbox.org", false)]
    public void A_known_provider_gets_its_server_with_tls(string address, string host, bool appPassword)
    {
        var proposal = MailboxSettingsProposer.Propose(address, microsoftSignInConfigured: false)!;

        proposal.Kind.ShouldBe(MailboxProposalKind.Imap);
        proposal.Source.ShouldBe(MailboxProposalSource.KnownProvider);
        proposal.ProviderName.ShouldNotBeNullOrEmpty();
        proposal.Host.ShouldBe(host);
        proposal.Port.ShouldBe(MailboxProposalDefaults.ImapTlsPort);
        proposal.UseSsl.ShouldBe(true);
        proposal.AppPasswordLikely.ShouldBe(appPassword);
        proposal.UserName.ShouldBe(address);
    }

    [TestCase("anna@example.ch", "example.ch", "imap.example.ch")]
    [TestCase("anna@Mail.Example.CH.", "mail.example.ch", "imap.mail.example.ch")]
    [TestCase("anna@müller.ch", "xn--mller-kva.ch", "imap.xn--mller-kva.ch")]
    [TestCase("anna@xn--mller-kva.ch", "xn--mller-kva.ch", "imap.xn--mller-kva.ch")]
    [TestCase("anna@outlook.com.example.ch", "outlook.com.example.ch", "imap.outlook.com.example.ch")]
    [TestCase("anna@aol.com", "aol.com", "imap.aol.com")]
    [TestCase("anna@ymail.com", "ymail.com", "imap.ymail.com")]
    public void Any_other_domain_gets_a_derived_guess(string address, string domain, string host)
    {
        var proposal = MailboxSettingsProposer.Propose(address, microsoftSignInConfigured: false)!;

        proposal.Domain.ShouldBe(domain);
        proposal.Kind.ShouldBe(MailboxProposalKind.Imap);
        proposal.Source.ShouldBe(MailboxProposalSource.Derived);
        proposal.Host.ShouldBe(host);
        proposal.Port.ShouldBe(MailboxProposalDefaults.ImapTlsPort);
        proposal.UseSsl.ShouldBe(true);
        proposal.ProviderName.ShouldBeNull();
        proposal.AppPasswordLikely.ShouldBeFalse();
    }

    [TestCase("gm\u0430il.com")]
    [TestCase("outl\u043e\u043ek.com")]
    [TestCase("hotmail.c\u043em")]
    [TestCase("gmail.c\u043em")]
    public void A_unicode_look_alike_is_never_taken_for_the_real_domain(string domain)
    {
        var proposal = MailboxSettingsProposer.Propose("anna@" + domain, microsoftSignInConfigured: true)!;

        proposal.Source.ShouldBe(MailboxProposalSource.Derived);
        proposal.Kind.ShouldBe(MailboxProposalKind.Imap);
        proposal.Domain.ShouldContain("xn--");
        proposal.Host.ShouldBe("imap." + proposal.Domain);
    }

    [Test]
    public void A_full_width_letter_is_mapped_to_ascii_by_the_idna_rules_and_the_real_provider_is_proposed()
    {
        var fullWidthG = char.ConvertFromUtf32(FullWidthLatinSmallG);
        var address = $"anna@{fullWidthG}mail.com";

        var proposal = MailboxSettingsProposer.Propose(address, microsoftSignInConfigured: false)!;

        proposal.Domain.ShouldBe("gmail.com");
        proposal.Host.ShouldBe("imap.gmail.com");
        proposal.UserName.ShouldBe(address);
    }

    [TestCase("no-at-sign")]
    [TestCase("")]
    [TestCase("@example.ch")]
    [TestCase("anna@")]
    [TestCase("anna@localhost")]
    [TestCase("anna@b")]
    [TestCase("anna@[127.0.0.1]")]
    [TestCase("anna@127.0.0.1")]
    [TestCase("anna@1.2.3.4")]
    [TestCase("anna@exa mple.ch")]
    [TestCase(" anna@example.ch")]
    [TestCase("anna@example.ch ")]
    [TestCase("anna @example.ch")]
    [TestCase("anna@-example.ch")]
    [TestCase("anna@example-.ch")]
    [TestCase("anna@example..ch")]
    [TestCase("anna@example.ch..")]
    [TestCase("anna@.example.ch")]
    [TestCase("anna@.")]
    [TestCase("anna@example.c_h")]
    [TestCase("anna@exa_mple.ch")]
    [TestCase("anna@exa/mple.ch")]
    [TestCase("anna@example.ch:993")]
    [TestCase("anna@example.ch/path")]
    [TestCase("anna@example.ch#x")]
    [TestCase("anna@example.ch?x")]
    [TestCase("anna@user:pw@example.ch")]
    [TestCase("anna@@example.ch")]
    [TestCase("a@b@example.ch")]
    [TestCase("anna@example.ch\r\nX: y")]
    [TestCase("anna@example.ch\r\n")]
    [TestCase("anna@example.ch\n")]
    [TestCase("anna@example.ch\t")]
    [TestCase("anna@example.ch\0")]
    [TestCase("anna@exa\u0000mple.ch")]
    [TestCase("anna@exa\u200Bmple.ch")]
    [TestCase("anna@example.ch\u202E")]
    [TestCase("anna@exa\u00A0mple.ch")]
    [TestCase("anna@exa\u2028mple.ch")]
    [TestCase("anna@exa\uFEFFmple.ch")]
    [TestCase("anna@\u2060example.ch")]
    [TestCase("anna@exam\uD800ple.ch")]
    public void An_unusable_address_gets_no_proposal(string address)
    {
        MailboxSettingsProposer.Propose(address, microsoftSignInConfigured: false).ShouldBeNull();
    }

    [Test]
    public void A_label_longer_than_63_characters_gets_no_proposal()
    {
        var longLabel = new string('a', 64);
        var longestLabel = new string('a', 63);

        MailboxSettingsProposer.Propose($"anna@{longLabel}.ch", microsoftSignInConfigured: false).ShouldBeNull();
        MailboxSettingsProposer.Propose($"anna@{longestLabel}.ch", microsoftSignInConfigured: false).ShouldNotBeNull();
    }

    [Test]
    public void A_domain_whose_ascii_form_would_make_the_derived_host_too_long_gets_no_proposal()
    {
        const string UmlautLabel = "ü";
        string Address(int labels) => "anna@" + string.Concat(Enumerable.Repeat(UmlautLabel + ".", labels)) + "ch";

        var fits = MailboxSettingsProposer.Propose(Address(30), microsoftSignInConfigured: false);
        var tooLong = MailboxSettingsProposer.Propose(Address(31), microsoftSignInConfigured: false);

        Address(31).Length.ShouldBeLessThan(FieldLimits.NameLength);
        fits.ShouldNotBeNull();
        fits.Host!.Length.ShouldBeLessThanOrEqualTo(MaxHostNameLength);
        fits.Domain.Length.ShouldBe(242);
        tooLong.ShouldBeNull();
    }

    [Test]
    public void An_address_longer_than_the_field_limit_gets_no_proposal()
    {
        var address = new string('a', FieldLimits.NameLength) + "@example.ch";

        MailboxSettingsProposer.Propose(address, microsoftSignInConfigured: false).ShouldBeNull();
    }

    [Test]
    public void A_proposal_never_carries_a_host_that_is_not_a_plain_host_name()
    {
        string[] addresses =
        [
            "anna@example.ch", "anna@müller.ch", "anna@Mail.Example.CH.", "anna@gmail.com", "anna@xn--80ak6aa92e.com",
            "anna@\uFF47mail.com", "anna@exa\u00ADmple.ch",
        ];

        foreach (var address in addresses)
        {
            var proposal = MailboxSettingsProposer.Propose(address, microsoftSignInConfigured: false);
            if (proposal?.Host is { } host)
            {
                Regex.IsMatch(host, MailboxProposalDefaults.DomainPattern).ShouldBeTrue(address);
                host.ShouldBe(host.ToLowerInvariant());
            }
        }
    }

    [Test]
    public void The_provider_table_is_consistent()
    {
        var domains = KnownMailProviders.All.SelectMany(provider => provider.Domains).ToList();

        domains.ShouldBe(domains.Distinct(StringComparer.Ordinal).ToList());
        foreach (var provider in KnownMailProviders.All)
        {
            provider.Name.ShouldNotBeNullOrWhiteSpace();
            provider.Domains.ShouldNotBeEmpty();
            provider.ImapPort.ShouldBe(MailboxProposalDefaults.ImapTlsPort);
            Regex.IsMatch(provider.ImapHost, MailboxProposalDefaults.DomainPattern).ShouldBeTrue(provider.Name);
            foreach (var domain in provider.Domains)
            {
                domain.ShouldBe(domain.ToLowerInvariant());
                Regex.IsMatch(domain, MailboxProposalDefaults.DomainPattern).ShouldBeTrue(domain);
                Regex.IsMatch(domain, MailboxProposalDefaults.MicrosoftConsumerDomainPattern).ShouldBeFalse(domain);
            }
        }
    }

    [TestCase("mx1.mail.hostpoint.ch.", "Hostpoint", "imap.mail.hostpoint.ch", false)]
    [TestCase("MX2.Mail.Hostpoint.CH", "Hostpoint", "imap.mail.hostpoint.ch", false)]
    [TestCase("smtp.google.com", "Google Workspace", "imap.gmail.com", true)]
    [TestCase("alt1.aspmx.l.google.com", "Google Workspace", "imap.gmail.com", true)]
    [TestCase("mx01.mail.icloud.com", "iCloud Mail", "imap.mail.me.com", true)]
    [TestCase("mx.zoho.com", "Zoho Mail", "imappro.zoho.com", false)]
    [TestCase("mta-gw.infomaniak.ch", "Infomaniak", "mail.infomaniak.com", true)]
    public void A_known_mail_exchanger_replaces_the_guess_with_the_providers_fixed_server(
        string exchanger, string provider, string host, bool appPassword)
    {
        var derived = MailboxSettingsProposer.Propose("info@klacks-software.ch", microsoftSignInConfigured: false)!;

        var proposal = MailboxSettingsProposer.FromExchangers(derived, ["mail.unknown.example", exchanger]);

        proposal.Kind.ShouldBe(MailboxProposalKind.Imap);
        proposal.Source.ShouldBe(MailboxProposalSource.MailExchanger);
        proposal.ProviderName.ShouldBe(provider);
        proposal.Host.ShouldBe(host);
        proposal.Port.ShouldBe(MailboxProposalDefaults.ImapTlsPort);
        proposal.UseSsl.ShouldBe(true);
        proposal.AppPasswordLikely.ShouldBe(appPassword);
        proposal.UserName.ShouldBe("info@klacks-software.ch");
        proposal.Domain.ShouldBe("klacks-software.ch");
    }

    [TestCase("contoso-com.mail.protection.outlook.com")]
    [TestCase("contosotest-com.o-v1.mx.microsoft.")]
    public void A_microsoft_365_exchanger_leads_to_the_microsoft_sign_in(string exchanger)
    {
        var derived = MailboxSettingsProposer.Propose("anna@contoso.ch", microsoftSignInConfigured: true)!;

        var proposal = MailboxSettingsProposer.FromExchangers(derived, [exchanger]);

        proposal.Kind.ShouldBe(MailboxProposalKind.Microsoft);
        proposal.Source.ShouldBe(MailboxProposalSource.MailExchanger);
        proposal.Host.ShouldBeNull();
        proposal.Port.ShouldBeNull();
        proposal.UseSsl.ShouldBeNull();
        proposal.MicrosoftSignInConfigured.ShouldBeTrue();
    }

    [Test]
    public void A_proton_exchanger_is_named_as_unsupported_without_a_server()
    {
        var derived = MailboxSettingsProposer.Propose("anna@proton-domain.ch", microsoftSignInConfigured: false)!;

        var proposal = MailboxSettingsProposer.FromExchangers(derived, ["mail.protonmail.ch", "mailsec.protonmail.ch"]);

        proposal.Kind.ShouldBe(MailboxProposalKind.Unsupported);
        proposal.ProviderName.ShouldBe("Proton Mail");
        proposal.Host.ShouldBeNull();
    }

    [TestCase("mx1.mail.hostpoint.ch.evil.example")]
    [TestCase("evilmail.protection.outlook.com.example")]
    [TestCase("xmx1.mail.hostpoint.ch")]
    [TestCase("mail.protection.outlook.com")]
    [TestCase(".mx.microsoft")]
    [TestCase("aspmx.l.google.com.example")]
    [TestCase("")]
    public void A_look_alike_or_unknown_exchanger_keeps_the_marked_guess(string exchanger)
    {
        var derived = MailboxSettingsProposer.Propose("anna@example.ch", microsoftSignInConfigured: false)!;

        var proposal = MailboxSettingsProposer.FromExchangers(derived, [exchanger]);

        proposal.ShouldBe(derived);
        proposal.Source.ShouldBe(MailboxProposalSource.Derived);
        proposal.Host.ShouldBe("imap.example.ch");
    }

    [Test]
    public void The_mail_exchanger_table_is_consistent()
    {
        foreach (var provider in KnownMailExchangers.All)
        {
            provider.Name.ShouldNotBeNullOrWhiteSpace();
            (provider.ExchangerHosts.Count + provider.ExchangerSuffixes.Count).ShouldBeGreaterThan(0, provider.Name);
            (provider.ImapHost is not null).ShouldBe(provider.Kind == MailboxProposalKind.Imap, provider.Name);
            foreach (var host in provider.ExchangerHosts.Concat(provider.ImapHost is null ? [] : [provider.ImapHost]))
            {
                Regex.IsMatch(host, MailboxProposalDefaults.DomainPattern).ShouldBeTrue(host);
            }

            foreach (var suffix in provider.ExchangerSuffixes)
            {
                suffix.ShouldStartWith(".");
                Regex.IsMatch(suffix[1..], MailboxProposalDefaults.DomainPattern).ShouldBeTrue(suffix);
            }
        }
    }
}
