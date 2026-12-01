// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The open link of a Telegram note exists only where Telegram documents a message link: a supergroup message
/// (<c>https://t.me/c/&lt;channel id&gt;/&lt;message id&gt;</c>). A private chat only starts the program (<c>tg://user?id=</c>, kind App);
/// a basic group gets none.
/// </summary>
[TestFixture]
public class TelegramNoteLinkBuilderTests
{
    private readonly TelegramNoteLinkBuilder _builder = new();

    [Test]
    public void A_supergroup_message_links_to_the_message()
    {
        _builder.Build(Source("s1234567890:88")).ShouldBe("https://t.me/c/1234567890/88");
    }

    [TestCase("g42:7")]
    [TestCase("s0:1")]
    [TestCase("s12/../x:1")]
    [TestCase("s12:1?x=y")]
    [TestCase("C0CHAN01:1795766400.000100")]
    [TestCase("")]
    public void Anything_else_has_no_link(string externalId)
    {
        _builder.Build(Source(externalId)).ShouldBeNull();
    }

    [Test]
    public void The_builder_serves_telegram_accounts()
    {
        _builder.Kind.ShouldBe(SourceKind.Telegram);
    }

    [Test]
    public void A_supergroup_link_is_exact_and_direct_and_a_private_chat_only_starts_the_program()
    {
        _builder.Link(Source("s1234567890:88"))
            .ShouldBe(new NoteOpenLink(NoteOpenLinkKind.Exact, NoteOpenVia.Direct, "https://t.me/c/1234567890/88"));
        _builder.Link(Source("u123456789:4521"))
            .ShouldBe(new NoteOpenLink(NoteOpenLinkKind.App, NoteOpenVia.Direct, "tg://user?id=123456789"));
        _builder.Link(Source("g42:7")).ShouldBeNull();
    }

    [Test]
    public void A_private_chat_link_takes_digits_only()
    {
        _builder.Link(Source("u12/../x:4521")).ShouldBeNull();
        _builder.Link(Source("u0:1")).ShouldBeNull();
        _builder.Link(Source("u-5:1")).ShouldBeNull();
    }

    private static NoteLinkSource Source(string externalId) => new(SourceKind.Telegram, null, externalId, null);
}
