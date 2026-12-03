// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The open link of a Misskey note is built only from the stored server host (validated again) and the id of the external id
/// (validated again), put into one fixed format; any input outside those alphabets gives no link at all, never an altered one.
/// </summary>
[TestFixture]
public class MisskeyNoteLinkBuilderTests
{
    private const string Host = "misskey.example";
    private const string NoteId = "9z0aaaaaaa";

    private readonly MisskeyNoteLinkBuilder _builder = new();

    [Test]
    public void A_note_gives_the_notes_link_and_a_chat_message_the_chat_link()
    {
        _builder.Build(Source(Host, $"note:{NoteId}")).ShouldBe($"https://misskey.example/notes/{NoteId}");
        _builder.Build(Source(Host, $"chat:{NoteId}")).ShouldBe($"https://misskey.example/chat/messages/{NoteId}");
        _builder.Build(Source("Misskey.Example", $"note:{NoteId}")).ShouldBe($"https://misskey.example/notes/{NoteId}");
    }

    [TestCase("localhost")]
    [TestCase("evil.example/x")]
    [TestCase("misskey.example:8443")]
    [TestCase("user@misskey.example")]
    [TestCase("10.0.0.1")]
    [TestCase("")]
    [TestCase(null)]
    public void A_bad_host_gives_null(string? host)
    {
        _builder.Build(Source(host, $"note:{NoteId}")).ShouldBeNull();
        _builder.Link(Source(host, $"note:{NoteId}")).ShouldBeNull();
    }

    [TestCase("")]
    [TestCase(NoteId)]
    [TestCase("note:")]
    [TestCase("note:short")]
    [TestCase("note:9z0aaaaaaa/../x")]
    [TestCase("note:9z0aaaaaaa?a=1")]
    [TestCase("note:9z0aaaaaaa#top")]
    [TestCase("note:9z0aaaaaaa ")]
    [TestCase("other:9z0aaaaaaa")]
    [TestCase("chat:9z0aaaaaaa\n")]
    [TestCase("note:abcdefghijklmnopqrstuvwxyz0")]
    public void A_bad_id_gives_null(string externalId)
    {
        _builder.Build(Source(Host, externalId)).ShouldBeNull();
    }

    [Test]
    public void The_link_is_exact_and_direct()
    {
        var link = _builder.Link(Source(Host, $"note:{NoteId}"));

        link.ShouldNotBeNull();
        link.Kind.ShouldBe(NoteOpenLinkKind.Exact);
        link.Via.ShouldBe(NoteOpenVia.Direct);
        link.Url.ShouldBe($"https://misskey.example/notes/{NoteId}");
    }

    [Test]
    public void The_kind_is_misskey_and_the_resolver_offers_the_link()
    {
        _builder.Kind.ShouldBe(SourceKind.Misskey);
        new NoteLinkResolver([new SlackNoteLinkBuilder(), _builder]).For(Source(Host, $"chat:{NoteId}"))
            .ShouldBe($"https://misskey.example/chat/messages/{NoteId}");
    }

    private static NoteLinkSource Source(string? host, string externalId) =>
        new(SourceKind.Misskey, null, externalId, null, Guid.NewGuid(), SourceAuthKind.MisskeyToken, "owner", host);
}
