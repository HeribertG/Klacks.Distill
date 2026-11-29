// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// A mail whose stored verdict is Failed gets no open action of any kind through the single link seam (owner decision: a forged mail
/// never gets an open button), not even the set-up offer; a verified or ordinary mail keeps what it had.
/// </summary>
[TestFixture]
public class ForgedServiceMailLinkBlockerTests
{
    [TestCase(ServiceAuthenticity.Failed, true)]
    [TestCase(ServiceAuthenticity.Verified, false)]
    [TestCase(ServiceAuthenticity.None, false)]
    public void Only_a_forged_service_mail_is_blocked(ServiceAuthenticity authenticity, bool blocked)
    {
        new ForgedServiceMailLinkBlocker().Blocks(Microsoft(MailOpenLinkState.Enabled, authenticity)).ShouldBe(blocked);
    }

    [Test]
    public void Through_the_resolver_a_forged_mail_has_neither_a_link_nor_a_set_up_offer()
    {
        var resolver = new NoteLinkResolver([new MailNoteLinkBuilder()], new ForgedServiceMailLinkBlocker());

        resolver.LinkFor(Microsoft(MailOpenLinkState.Enabled, ServiceAuthenticity.Failed)).ShouldBeNull();
        resolver.RefusalFor(Microsoft(MailOpenLinkState.NotSetUp, ServiceAuthenticity.Failed)).ShouldBe(MailOpenLinkRefusal.NoOpenLink);
        resolver.LinkFor(Microsoft(MailOpenLinkState.Enabled, ServiceAuthenticity.Verified)).ShouldNotBeNull();
        resolver.RefusalFor(Microsoft(MailOpenLinkState.NotSetUp, ServiceAuthenticity.None)).ShouldBe(MailOpenLinkRefusal.OpenLinksNotSetUp);
    }

    [Test]
    public void The_string_form_names_the_authenticity_and_nothing_of_the_mail()
    {
        var printed = Microsoft(MailOpenLinkState.Enabled, ServiceAuthenticity.Failed).ToString();

        printed.ShouldContain("ServiceAuthenticity = Failed");
        printed.ShouldNotContain("hotmail");
        printed.ShouldNotContain("<a@b>");
    }

    private static NoteLinkSource Microsoft(MailOpenLinkState state, ServiceAuthenticity authenticity) => new(
        SourceKind.Imap, null, "7:42", null, Guid.NewGuid(), SourceAuthKind.MicrosoftOAuth, "me@hotmail.com", "outlook.office365.com",
        "<a@b>", state, authenticity);
}
