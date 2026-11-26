// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mail;
using MailKit;
using MailKit.Net.Imap;
using MimeKit;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class ImapStoredMessageLookupTests
{
    private const long UidValidity = 7;
    private const long Uid = 42;

    [Test]
    public async Task A_message_that_is_still_there_is_found_with_its_stored_external_id()
    {
        var result = await Lookup(UidValidity, exists: true, fetch: (_, _) => Task.FromResult(NewMessage()));

        result.Fetch.Status.ShouldBe(StoredMessageStatus.Found);
        result.Fetch.Message.ShouldNotBeNull();
        result.Fetch.Message.Uid.ShouldBe(Uid);
        result.Fetch.Message.ExternalId.ShouldBe("7:42");
        result.Fetch.Message.BodyText.ShouldBe("Body text");
    }

    [Test]
    public async Task A_changed_uid_validity_is_reported_without_searching_or_fetching_by_uid()
    {
        var searched = false;
        var fetched = false;

        var result = await ImapStoredMessageLookup.FindAsync(
            UidValidity, Uid, UidValidity + 1,
            (_, _) => { searched = true; return Task.FromResult(true); },
            (_, _) => { fetched = true; return Task.FromResult(NewMessage()); },
            CancellationToken.None);

        result.Fetch.Status.ShouldBe(StoredMessageStatus.FolderChanged);
        searched.ShouldBeFalse();
        fetched.ShouldBeFalse();
    }

    [Test]
    public async Task A_message_the_search_does_not_find_is_gone_and_is_not_fetched()
    {
        var fetched = false;

        var result = await Lookup(UidValidity, exists: false, fetch: (_, _) => { fetched = true; return Task.FromResult(NewMessage()); });

        result.Fetch.Status.ShouldBe(StoredMessageStatus.Gone);
        fetched.ShouldBeFalse();
    }

    [Test]
    public async Task A_message_that_disappears_between_search_and_fetch_is_gone()
    {
        var result = await Lookup(UidValidity, exists: true, fetch: (_, _) => throw new MessageNotFoundException("gone"));

        result.Fetch.Status.ShouldBe(StoredMessageStatus.Gone);
    }

    [Test]
    public async Task A_message_that_cannot_be_parsed_is_unreadable_and_names_only_the_exception_type()
    {
        var result = await Lookup(UidValidity, exists: true, fetch: (_, _) => throw new FormatException("broken MIME"));

        result.Fetch.Status.ShouldBe(StoredMessageStatus.Unreadable);
        result.Fetch.Message.ShouldBeNull();
        result.UnreadableErrorType.ShouldBe(nameof(FormatException));
    }

    [Test]
    public async Task A_connection_level_failure_propagates()
    {
        await Should.ThrowAsync<ImapProtocolException>(
            () => Lookup(UidValidity, exists: true, fetch: (_, _) => throw new ImapProtocolException("protocol error")));
    }

    [Test]
    public async Task The_search_and_the_fetch_ask_for_exactly_the_stored_uid()
    {
        var asked = new List<uint>();

        await ImapStoredMessageLookup.FindAsync(
            UidValidity, Uid, UidValidity,
            (uid, _) => { asked.Add(uid); return Task.FromResult(true); },
            (uid, _) => { asked.Add(uid); return Task.FromResult(NewMessage()); },
            CancellationToken.None);

        asked.ShouldBe([42u, 42u]);
    }

    private static Task<ImapStoredLookupResult> Lookup(
        long folderUidValidity, bool exists, Func<uint, CancellationToken, Task<MimeMessage>> fetch) =>
        ImapStoredMessageLookup.FindAsync(
            UidValidity, Uid, folderUidValidity, (_, _) => Task.FromResult(exists), fetch, CancellationToken.None);

    private static MimeMessage NewMessage()
    {
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress("Anna", "anna@example.org"));
        message.Subject = "Subject";
        message.Body = new TextPart("plain") { Text = "Body text" };
        return message;
    }
}
