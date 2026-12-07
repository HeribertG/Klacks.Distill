// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

/// <summary>
/// Which From domains belong to a service (design D4 and the look-alike list of section 11.1): the domain itself and its
/// sub-domains, after normalisation (lower case, trailing dots removed, IDNA ASCII form); never a look-alike.
/// </summary>
[TestFixture]
public class ServiceDomainRuleTests
{
    [TestCase("github.com")]
    [TestCase("GITHUB.COM")]
    [TestCase("github.com.")]
    [TestCase("noreply.github.com")]
    [TestCase("Noreply.GitHub.com.")]
    public void A_service_domain_and_its_sub_domains_belong(string raw)
    {
        ServiceDomainRule.Belongs(MailDomain.Normalize(raw), [KnownServices.GitHubDomain]).ShouldBeTrue();
    }

    [TestCase("github.com.evil.example")]
    [TestCase("githubnotify.com")]
    [TestCase("evil-github.com")]
    [TestCase("github.co")]
    [TestCase("evil.example")]
    [TestCase("xn--gthub-cta.com")]
    [TestCase("gíthub.com")]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase(".")]
    public void A_look_alike_or_empty_domain_does_not_belong(string raw)
    {
        ServiceDomainRule.Belongs(MailDomain.Normalize(raw), [KnownServices.GitHubDomain]).ShouldBeFalse();
    }

    [Test]
    public void A_full_width_look_alike_normalises_to_the_real_domain_or_to_nothing()
    {
        MailDomain.Normalize("ｇｉｔｈｕｂ.com").ShouldBeOneOf("github.com", null);
    }

    [Test]
    public void Normalisation_lowers_trims_trailing_dots_and_converts_to_ascii()
    {
        MailDomain.Normalize("Mail.Example.ORG.").ShouldBe("mail.example.org");
        MailDomain.Normalize("bücher.example").ShouldBe("xn--bcher-kva.example");
        MailDomain.Normalize(null).ShouldBeNull();
        MailDomain.Normalize("a@b.example").ShouldBeNull();
    }

    [TestCase("facebookmail.com", "facebook")]
    [TestCase("facebook.com", "facebook")]
    [TestCase("mail.instagram.com", "instagram")]
    [TestCase("linkedin.com", "linkedin")]
    [TestCase("e.linkedin.com", "linkedin")]
    [TestCase("redditmail.com", "reddit")]
    [TestCase("reddit.com", "reddit")]
    [TestCase("discord.com", "discord")]
    [TestCase("discordapp.com", "discord")]
    [TestCase("account.tiktok.com", "tiktok")]
    [TestCase("snapchat.com", "snapchat")]
    [TestCase("quora.com", "quora")]
    [TestCase("inspire.pinterest.com", "pinterest")]
    [TestCase("tumblr.com", "tumblr")]
    [TestCase("teams.mail.microsoft", "teams")]
    public void A_mail_claims_the_service_whose_domain_it_comes_from(string raw, string key)
    {
        var claimed = ServiceDomainRule.Claimed([MailDomain.Normalize(raw)]);

        claimed.ShouldNotBeNull();
        claimed.Key.ShouldBe(key);
    }

    [TestCase("facebookmail.com.evil")]
    [TestCase("evilfacebookmail.com")]
    [TestCase("faceb00k.com")]
    [TestCase("linkedin-mail.com")]
    [TestCase("reddit.co")]
    [TestCase("meta.com")]
    [TestCase("fасebook.com")]
    [TestCase("discord.gg")]
    [TestCase("disc0rd.com")]
    [TestCase("tiktok.co")]
    [TestCase("snapchat-mail.com")]
    [TestCase("pinterest.co")]
    [TestCase("mail.microsoft")]
    public void A_look_alike_of_a_social_service_claims_nothing(string raw)
    {
        var normalised = MailDomain.Normalize(raw);

        normalised.ShouldNotBe("facebook.com");
        ServiceDomainRule.Claimed([normalised]).ShouldBeNull();
    }

    [Test]
    public void A_mail_claims_github_when_any_from_domain_belongs()
    {
        ServiceDomainRule.Claimed(["github.com"])!.Key.ShouldBe(KnownServices.GitHubKey);
        ServiceDomainRule.Claimed(["example.org", "noreply.github.com"])!.Key.ShouldBe(KnownServices.GitHubKey);
        ServiceDomainRule.Claimed(["example.org"]).ShouldBeNull();
        ServiceDomainRule.Claimed([null]).ShouldBeNull();
        ServiceDomainRule.Claimed([]).ShouldBeNull();
    }
}
