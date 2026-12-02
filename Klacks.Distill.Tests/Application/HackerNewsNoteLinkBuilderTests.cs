// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The open link of a Hacker News note is the item page of the reply, built only from the reply id of the external id (validated
/// again) in one fixed format; any other input gives no link at all.
/// </summary>
[TestFixture]
public class HackerNewsNoteLinkBuilderTests
{
    private const string ExternalId = "8863:8000";
    private const string ExpectedLink = "https://news.ycombinator.com/item?id=8863";

    private readonly HackerNewsNoteLinkBuilder _builder = new();

    [Test]
    public void A_valid_external_id_gives_the_item_link_of_the_reply()
    {
        _builder.Build(Source(ExternalId)).ShouldBe(ExpectedLink);
    }

    [TestCase("")]
    [TestCase("8863")]
    [TestCase("8863:")]
    [TestCase(":8000")]
    [TestCase("8863:8000:1")]
    [TestCase("abc:8000")]
    [TestCase("08863:8000")]
    [TestCase("8863:80/00")]
    public void A_malformed_external_id_gives_null(string externalId)
    {
        _builder.Build(Source(externalId)).ShouldBeNull();
        _builder.Link(Source(externalId)).ShouldBeNull();
    }

    [Test]
    public void No_input_adds_a_path_or_query()
    {
        foreach (var replyId in new[] { "8863/../x", "8863&a=1", "8863#top", "8863%2f", "8863 " })
        {
            _builder.Build(Source($"{replyId}:8000")).ShouldBeNull(replyId);
        }

        var link = _builder.Build(Source(ExternalId))!;
        link.Count(character => character == '/').ShouldBe(ExpectedLink.Count(character => character == '/'));
        link.Count(character => character == '?').ShouldBe(1);
        link.ShouldNotContain("&");
        link.ShouldNotContain("#");
    }

    [Test]
    public void The_kind_is_hacker_news_and_the_link_is_exact()
    {
        _builder.Kind.ShouldBe(SourceKind.HackerNews);
        var link = _builder.Link(Source(ExternalId));

        link.ShouldNotBeNull();
        link.Kind.ShouldBe(NoteOpenLinkKind.Exact);
        link.Via.ShouldBe(NoteOpenVia.Direct);
        link.Url.ShouldBe(ExpectedLink);
    }

    [Test]
    public void The_resolver_offers_the_link_for_a_hacker_news_note()
    {
        var resolver = new NoteLinkResolver([new MastodonNoteLinkBuilder(), _builder]);

        resolver.For(Source(ExternalId)).ShouldBe(ExpectedLink);
        resolver.LinkFor(Source(ExternalId))!.Kind.ShouldBe(NoteOpenLinkKind.Exact);
    }

    private static NoteLinkSource Source(string externalId) =>
        new(SourceKind.HackerNews, null, externalId, null, Guid.NewGuid(), SourceAuthKind.PublicProfile, "owner", string.Empty);
}
