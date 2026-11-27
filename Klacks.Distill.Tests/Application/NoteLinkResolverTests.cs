// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class NoteLinkResolverTests
{
    private readonly NoteLinkResolver _resolver = new([new SlackNoteLinkBuilder()]);

    [Test]
    public void A_kind_without_a_builder_or_a_missing_source_gives_no_link()
    {
        _resolver.For(new NoteLinkSource(SourceKind.Imap, null, "7:42", null)).ShouldBeNull();
        _resolver.For(new NoteLinkSource(SourceKind.Imap, "https://example.slack.com/", "C0CHAN01:1.000001", null)).ShouldBeNull();
        _resolver.For(null).ShouldBeNull();
    }

    [Test]
    public void A_slack_source_goes_to_the_slack_builder()
    {
        _resolver.For(new NoteLinkSource(SourceKind.Slack, "https://example.slack.com/", "D0CONV01:1.000001", null))
            .ShouldBe("https://example.slack.com/archives/D0CONV01/p1000001");
    }
}
