// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

/// <summary>
/// A sender block rule holds back a mail of exactly its address (or, chosen on purpose, its whole domain but no sub-domain), with an
/// optional subject phrase, letter case ignored; a forged sender is never held back.
/// </summary>
[TestFixture]
public class SenderBlockMatcherTests
{
    private const string JobsAddress = "jobs-noreply@linkedin.com";

    private static SenderBlockRule Rule(string sender, SenderBlockScope scope = SenderBlockScope.Address, string? phrase = null) => new()
    {
        Id = Guid.NewGuid(),
        Channel = SenderBlockChannel.Mail,
        Scope = scope,
        Sender = sender,
        SubjectPhrase = phrase,
    };

    private static SenderBlockRule? Match(
        SenderBlockRule rule, string address, string subject = "New jobs for you",
        ServiceAuthenticity authenticity = ServiceAuthenticity.None) =>
        SenderBlockMatcher.FirstMatch([rule], SenderBlockChannel.Mail, address, subject, authenticity);

    [TestCase(JobsAddress)]
    [TestCase("Jobs-NoReply@LinkedIn.com")]
    [TestCase(" jobs-noreply@linkedin.com ")]
    public void An_address_rule_holds_back_its_exact_address_in_any_letter_case(string address) =>
        Match(Rule(JobsAddress), address).ShouldNotBeNull();

    [TestCase("messages-noreply@linkedin.com")]
    [TestCase("jobs-noreply@linkedin.com.evil.example")]
    [TestCase("xjobs-noreply@linkedin.com")]
    [TestCase("")]
    [TestCase("not an address")]
    public void An_address_rule_lets_every_other_sender_through(string address) => Match(Rule(JobsAddress), address).ShouldBeNull();

    [Test]
    public void A_domain_rule_holds_back_every_address_of_that_domain_but_no_sub_domain_and_no_look_alike()
    {
        var rule = Rule("linkedin.com", SenderBlockScope.Domain);

        Match(rule, "messages-noreply@LinkedIn.com").ShouldNotBeNull();
        Match(rule, "news@e.linkedin.com").ShouldBeNull();
        Match(rule, "someone@notlinkedin.com").ShouldBeNull();
    }

    [Test]
    public void A_subject_phrase_narrows_the_rule_letter_case_ignored()
    {
        var rule = Rule(JobsAddress, phrase: "Jobangebot");

        Match(rule, JobsAddress, "Neues JOBANGEBOT für dich").ShouldNotBeNull();
        Match(rule, JobsAddress, "Nachricht von Anna").ShouldBeNull();
        Match(rule, JobsAddress, "Neues Job​ange‮bot").ShouldNotBeNull();
    }

    [Test]
    public void A_forged_sender_is_never_held_back_so_its_warning_note_always_appears()
    {
        Match(Rule(JobsAddress), JobsAddress, authenticity: ServiceAuthenticity.Failed).ShouldBeNull();
        Match(Rule("linkedin.com", SenderBlockScope.Domain), JobsAddress, authenticity: ServiceAuthenticity.Failed).ShouldBeNull();
        Match(Rule(JobsAddress), JobsAddress, authenticity: ServiceAuthenticity.Verified).ShouldNotBeNull();
    }

    [Test]
    public void No_rule_holds_nothing_back() =>
        SenderBlockMatcher.FirstMatch([], SenderBlockChannel.Mail, JobsAddress, "x", ServiceAuthenticity.None).ShouldBeNull();

    [Test]
    public void A_domain_of_a_recognised_service_or_below_it_is_known_whatever_the_case()
    {
        SenderBlockMatcher.IsKnownServiceDomain("Jobs@LinkedIn.com").ShouldBeTrue();
        SenderBlockMatcher.IsKnownServiceDomain("news@e.linkedin.com").ShouldBeTrue();
        SenderBlockMatcher.IsKnownServiceDomain("anna@example.org").ShouldBeFalse();
        SenderBlockMatcher.IsKnownServiceDomain("evil@notlinkedin.com").ShouldBeFalse();
        SenderBlockMatcher.IsKnownServiceDomain("no-domain").ShouldBeFalse();
    }
}
