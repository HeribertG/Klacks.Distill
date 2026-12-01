// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The open link of a Mastodon note is built only from the stored instance host (validated again) and the status id of the external
/// id (validated again), put into one fixed format; any input outside those alphabets gives no link at all, never an altered one.
/// </summary>
[TestFixture]
public class MastodonNoteLinkBuilderTests
{
    private const string Host = "social.example";
    private const string ExternalId = "7001:5001";

    private readonly MastodonNoteLinkBuilder _builder = new();

    [Test]
    public void A_valid_host_and_external_id_give_the_status_link()
    {
        _builder.Build(Source(Host, ExternalId)).ShouldBe("https://social.example/web/statuses/5001");
    }

    [Test]
    public void An_upper_case_host_is_accepted_and_lowered()
    {
        _builder.Build(Source("Social.Example", ExternalId)).ShouldBe("https://social.example/web/statuses/5001");
    }

    [TestCase("localhost")]
    [TestCase("evil.example/x")]
    [TestCase("social.example:8443")]
    [TestCase("user@social.example")]
    [TestCase("10.0.0.1")]
    [TestCase("")]
    [TestCase(null)]
    public void A_tampered_host_gives_null(string? host)
    {
        _builder.Build(Source(host, ExternalId)).ShouldBeNull();
        _builder.Link(Source(host, ExternalId)).ShouldBeNull();
    }

    [TestCase("")]
    [TestCase("7001")]
    [TestCase("7001:")]
    [TestCase(":5001")]
    [TestCase("7001:5001:9")]
    [TestCase("abc:5001")]
    [TestCase("7001:50/01")]
    [TestCase("07001:5001")]
    [TestCase("7001:5001?x=1")]
    public void A_malformed_external_id_gives_null(string externalId)
    {
        _builder.Build(Source(Host, externalId)).ShouldBeNull();
    }

    [Test]
    public void No_input_can_add_a_path_segment_or_a_query()
    {
        foreach (var statusId in new[] { "5001/../x", "5001?a=1", "5001#top", "5001%2f", "5001 " })
        {
            _builder.Build(Source(Host, $"7001:{statusId}")).ShouldBeNull(statusId);
        }

        var link = _builder.Build(Source(Host, ExternalId))!;
        link.Count(character => character == '/').ShouldBe("https://social.example/web/statuses/5001".Count(character => character == '/'));
        link.ShouldNotContain("?");
        link.ShouldNotContain("#");
    }

    [Test]
    public void The_kind_is_mastodon()
    {
        _builder.Kind.ShouldBe(SourceKind.Mastodon);
    }

    [Test]
    public void The_link_is_exact_and_direct()
    {
        var link = _builder.Link(Source(Host, ExternalId));

        link.ShouldNotBeNull();
        link.Kind.ShouldBe(NoteOpenLinkKind.Exact);
        link.Via.ShouldBe(NoteOpenVia.Direct);
        link.Url.ShouldBe("https://social.example/web/statuses/5001");
    }

    [Test]
    public void The_resolver_offers_the_link_for_a_mastodon_note()
    {
        var resolver = new NoteLinkResolver([new SlackNoteLinkBuilder(), _builder]);

        resolver.For(Source(Host, ExternalId)).ShouldBe("https://social.example/web/statuses/5001");
        resolver.LinkFor(Source(Host, ExternalId))!.Kind.ShouldBe(NoteOpenLinkKind.Exact);
    }

    [Test]
    public void A_second_builder_for_the_same_kind_throws_at_construction()
    {
        Should.Throw<ArgumentException>(() => new NoteLinkResolver([_builder, new MastodonNoteLinkBuilder()]));
    }

    private static NoteLinkSource Source(string? host, string externalId) =>
        new(SourceKind.Mastodon, null, externalId, null, Guid.NewGuid(), SourceAuthKind.MastodonToken, "me@social.example", host);
}
