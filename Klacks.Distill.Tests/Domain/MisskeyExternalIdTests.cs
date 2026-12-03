// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

[TestFixture]
public class MisskeyExternalIdTests
{
    private const string NoteId = "9abcdefghi";
    private const string MessageId = "9zyxwvutsr";

    [Test]
    public void A_note_and_a_chat_message_round_trip()
    {
        var note = MisskeyExternalId.ForNote(NoteId);
        var chat = MisskeyExternalId.ForChat(MessageId);

        note.ShouldBe("note:9abcdefghi");
        chat.ShouldBe("chat:9zyxwvutsr");
        MisskeyExternalId.TryParse(note, out var noteKind, out var parsedNote).ShouldBeTrue();
        noteKind.ShouldBe(MisskeyItemKind.Note);
        parsedNote.ShouldBe(NoteId);
        MisskeyExternalId.TryParse(chat, out var chatKind, out var parsedChat).ShouldBeTrue();
        chatKind.ShouldBe(MisskeyItemKind.Chat);
        parsedChat.ShouldBe(MessageId);
    }

    [Test]
    public void The_prefixes_are_fixed()
    {
        MisskeyExternalId.NotePrefix.ShouldBe("note:");
        MisskeyExternalId.ChatPrefix.ShouldBe("chat:");
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("9abcdefghi")]
    [TestCase("note:")]
    [TestCase("chat:")]
    [TestCase("NOTE:9abcdefghi")]
    [TestCase("post:9abcdefghi")]
    [TestCase("note:9abcdefgh")]
    [TestCase("note:9abcdefghi\n")]
    [TestCase("note:9abcdefghi:1")]
    [TestCase("note: 9abcdefghi")]
    [TestCase("note:note:9abcdefghi")]
    [TestCase("chat:9abcdefghi-")]
    [TestCase("chat:abcdefghijklmnopqrstuvwxyz0")]
    public void No_prefix_an_unknown_prefix_and_a_bad_id_are_refused(string? value)
    {
        MisskeyExternalId.TryParse(value, out _, out var id).ShouldBeFalse();
        id.ShouldBeNull();
    }

    [Test]
    public void A_bad_id_is_not_built_into_an_external_id()
    {
        Should.Throw<ArgumentException>(() => MisskeyExternalId.ForNote("short"));
        Should.Throw<ArgumentException>(() => MisskeyExternalId.ForChat("9abcdefghi\n"));
        Should.Throw<ArgumentException>(() => MisskeyExternalId.ForNote(null!));
    }
}
