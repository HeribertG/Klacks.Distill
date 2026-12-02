// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The open link of a Discourse note is built only from the stored forum host (validated again) and the post id of the external id
/// (validated again), put into one fixed format; any input outside those alphabets gives no link at all, never an altered one.
/// </summary>
[TestFixture]
public class DiscourseNoteLinkBuilderTests
{
    private const string Host = "forum.example";

    private readonly DiscourseNoteLinkBuilder _builder = new();

    [Test]
    public void A_valid_post_id_gives_the_short_link_on_the_stored_host()
    {
        _builder.Build(Source(Host, "918273645")).ShouldBe("https://forum.example/p/918273645");
        _builder.Build(Source("Forum.Example", "7")).ShouldBe("https://forum.example/p/7");
    }

    [TestCase("localhost")]
    [TestCase("evil.example/x")]
    [TestCase("forum.example:8443")]
    [TestCase("user@forum.example")]
    [TestCase("10.0.0.1")]
    [TestCase("")]
    [TestCase(null)]
    public void A_bad_host_gives_null(string? host)
    {
        _builder.Build(Source(host, "918273645")).ShouldBeNull();
        _builder.Link(Source(host, "918273645")).ShouldBeNull();
    }

    [TestCase("")]
    [TestCase("0")]
    [TestCase("07")]
    [TestCase("12/../x")]
    [TestCase("12?a=1")]
    [TestCase("12#top")]
    [TestCase("12 ")]
    [TestCase("abc")]
    [TestCase("1234567890123456789")]
    public void A_bad_post_id_gives_null(string externalId)
    {
        _builder.Build(Source(Host, externalId)).ShouldBeNull();
    }

    [Test]
    public void The_link_is_exact_and_direct()
    {
        var link = _builder.Link(Source(Host, "918273645"));

        link.ShouldNotBeNull();
        link.Kind.ShouldBe(NoteOpenLinkKind.Exact);
        link.Via.ShouldBe(NoteOpenVia.Direct);
        link.Url.ShouldBe("https://forum.example/p/918273645");
    }

    [Test]
    public void The_kind_is_discourse_and_the_resolver_offers_the_link()
    {
        _builder.Kind.ShouldBe(SourceKind.Discourse);
        new NoteLinkResolver([new SlackNoteLinkBuilder(), _builder]).For(Source(Host, "5")).ShouldBe("https://forum.example/p/5");
    }

    private static NoteLinkSource Source(string? host, string externalId) =>
        new(SourceKind.Discourse, null, externalId, null, Guid.NewGuid(), SourceAuthKind.DiscourseUserApiKey, "owner", host);
}
