// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The stored form of a sender block rule: the sender in lower case (the domain only when asked), an address without a domain or
/// with white space refused, the subject phrase cleaned, trimmed and cut, blank as none, and a twin found without regard to case.
/// </summary>
[TestFixture]
public class SenderBlockInputRuleTests
{
    [TestCase(" Jobs-Listings@LinkedIn.com ", false, "jobs-listings@linkedin.com")]
    [TestCase("Jobs-Listings@LinkedIn.com", true, "linkedin.com")]
    [TestCase("a@b@Example.org", true, "example.org")]
    public void The_sender_is_stored_in_lower_case(string address, bool wholeDomain, string expected) =>
        SenderBlockInputRule.SenderOf(address, wholeDomain).ShouldBe(expected);

    [TestCase("")]
    [TestCase("no-domain")]
    [TestCase("@example.org")]
    [TestCase("someone@")]
    [TestCase("some one@example.org")]
    public void An_address_a_rule_cannot_name_is_refused(string address) => SenderBlockInputRule.SenderOf(address, false).ShouldBeNull();

    [Test]
    public void The_subject_phrase_is_cleaned_trimmed_and_cut_and_blank_is_none()
    {
        SenderBlockInputRule.SubjectPhraseOf("  Job‮angebot ").ShouldBe("Jobangebot");
        SenderBlockInputRule.SubjectPhraseOf("   ").ShouldBeNull();
        SenderBlockInputRule.SubjectPhraseOf(null).ShouldBeNull();
        SenderBlockInputRule.SubjectPhraseOf(new string('x', SenderBlockLimits.MaxSubjectPhraseLength + 5))!.Length
            .ShouldBe(SenderBlockLimits.MaxSubjectPhraseLength);
    }

    [Test]
    public void A_twin_is_found_without_regard_to_case_but_not_the_rule_itself()
    {
        var rule = new SenderBlockRule { Id = Guid.NewGuid(), Scope = SenderBlockScope.Address, Sender = "a@example.org", SubjectPhrase = "Jobs" };

        SenderBlockInputRule.IsTaken([rule], SenderBlockScope.Address, "A@Example.org", "jobs").ShouldBeTrue();
        SenderBlockInputRule.IsTaken([rule], SenderBlockScope.Address, "a@example.org", null).ShouldBeFalse();
        SenderBlockInputRule.IsTaken([rule], SenderBlockScope.Domain, "a@example.org", "Jobs").ShouldBeFalse();
        SenderBlockInputRule.IsTaken([rule], SenderBlockScope.Address, "a@example.org", "Jobs", rule.Id).ShouldBeFalse();
    }
}
