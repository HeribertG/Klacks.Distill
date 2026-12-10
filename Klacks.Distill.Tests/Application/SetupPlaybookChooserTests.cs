// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Application.SetupPlaybooks;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The branch choice per mail provider: the proposal of the real proposal service chooses the playbook, so the test fails when the
/// provider list of the proposal service and the playbooks drift apart.
/// </summary>
[TestFixture]
public class SetupPlaybookChooserTests
{
    private readonly SetupPlaybookChooser _chooser = new(new SetupPlaybookCatalogue());

    [TestCase("anna@hotmail.com", "mail-microsoft")]
    [TestCase("anna@outlook.com", "mail-microsoft")]
    [TestCase("anna@live.com", "mail-microsoft")]
    [TestCase("anna@gmail.com", "mail-gmail")]
    [TestCase("anna@yahoo.com", "mail-yahoo")]
    [TestCase("anna@icloud.com", "mail-icloud")]
    [TestCase("anna@gmx.net", "mail-gmx")]
    [TestCase("anna@web.de", "mail-webde")]
    [TestCase("anna@bluewin.ch", "mail-bluewin")]
    [TestCase("anna@t-online.de", "mail-telekom")]
    [TestCase("anna@posteo.de", "mail-posteo")]
    [TestCase("anna@mailbox.org", "mail-mailboxorg")]
    [TestCase("anna@aol.com", "mail-aol")]
    [TestCase("ANNA@AOL.COM", "mail-aol")]
    [TestCase("anna@example.org", "mail-generic")]
    [TestCase("anna@a-hostpoint-customer.example", "mail-generic")]
    public void The_address_chooses_the_playbook(string address, string expectedKey)
    {
        var proposal = MailboxSettingsProposer.Propose(address, microsoftSignInConfigured: true)!;

        _chooser.ForProposal(proposal.Kind, proposal.ProviderName, proposal.Domain).Key.ShouldBe(expectedKey);
    }

    [Test]
    public void A_microsoft_address_chooses_the_microsoft_playbook_even_when_the_sign_in_is_switched_off()
    {
        var proposal = MailboxSettingsProposer.Propose("anna@hotmail.com", microsoftSignInConfigured: false)!;

        _chooser.ForProposal(proposal.Kind, proposal.ProviderName, proposal.Domain).Key.ShouldBe(SetupPlaybookKeys.MailMicrosoft);
    }

    [TestCase("mx1.mail.hostpoint.ch.", "mail-hostpoint")]
    [TestCase("contoso-ch.mail.protection.outlook.com", "mail-microsoft")]
    [TestCase("mail.protonmail.ch", "mail-generic")]
    public void A_domain_recognised_from_its_mail_exchangers_chooses_the_providers_playbook(string exchanger, string expectedKey)
    {
        var derived = MailboxSettingsProposer.Propose("anna@a-customer.example", microsoftSignInConfigured: true)!;
        var proposal = MailboxSettingsProposer.FromExchangers(derived, [exchanger]);

        _chooser.ForProposal(proposal.Kind, proposal.ProviderName, proposal.Domain).Key.ShouldBe(expectedKey);
    }
}
