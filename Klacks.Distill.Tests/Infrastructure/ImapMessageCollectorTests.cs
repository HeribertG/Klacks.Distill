// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Sockets;
using Klacks.Distill.Api.Infrastructure.Mail;
using MailKit;
using MailKit.Net.Imap;
using MimeKit;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class ImapMessageCollectorTests
{
    private const long UidValidity = 7;

    private static readonly uint[] ThreeUids = [1, 2, 3];

    private static IEnumerable<Exception> ConnectionLevelFailures()
    {
        yield return new IOException("connection reset");
        yield return new ServiceNotConnectedException("not connected");
        yield return new ImapProtocolException("protocol error");
        yield return new SocketException();
        yield return new TimeoutException();
    }

    [Test]
    public async Task All_readable_messages_are_returned_and_none_is_unreadable()
    {
        var result = await ImapMessageCollector.CollectAsync(ThreeUids, UidValidity, ReadableFetch(), CancellationToken.None);

        result.Messages.Select(message => message.Uid).ShouldBe([1, 2, 3]);
        result.UnreadableUid.ShouldBeNull();
        result.UnreadableErrorType.ShouldBeNull();
    }

    [Test]
    public async Task A_message_that_cannot_be_parsed_stops_the_pass_and_the_later_ones_are_not_fetched()
    {
        var fetched = new List<uint>();

        var result = await ImapMessageCollector.CollectAsync(
            ThreeUids,
            UidValidity,
            (uid, _) =>
            {
                fetched.Add(uid);
                return uid == 2 ? throw new FormatException("broken MIME") : Task.FromResult(NewMessage());
            },
            CancellationToken.None);

        result.Messages.Select(message => message.Uid).ShouldBe([1]);
        result.UnreadableUid.ShouldBe(2);
        result.UnreadableErrorType.ShouldBe(nameof(FormatException));
        fetched.ShouldBe([1u, 2u]);
    }

    [TestCaseSource(nameof(ConnectionLevelFailures))]
    public async Task A_connection_level_failure_propagates_instead_of_marking_the_message_unreadable(Exception failure)
    {
        var thrown = await Should.ThrowAsync<Exception>(() => ImapMessageCollector.CollectAsync(
            ThreeUids,
            UidValidity,
            (uid, _) => uid == 2 ? throw failure : Task.FromResult(NewMessage()),
            CancellationToken.None));

        thrown.ShouldBeSameAs(failure);
    }

    [Test]
    public async Task Cancellation_propagates()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();

        await Should.ThrowAsync<OperationCanceledException>(() => ImapMessageCollector.CollectAsync(
            ThreeUids,
            UidValidity,
            (_, token) => throw new OperationCanceledException(token),
            source.Token));
    }

    [Test]
    public async Task A_cancellation_exception_without_a_cancelled_token_marks_the_message_unreadable()
    {
        var result = await ImapMessageCollector.CollectAsync(
            ThreeUids,
            UidValidity,
            (_, _) => throw new OperationCanceledException(),
            CancellationToken.None);

        result.Messages.ShouldBeEmpty();
        result.UnreadableUid.ShouldBe(1);
    }

    private static Func<uint, CancellationToken, Task<MimeMessage>> ReadableFetch() =>
        (_, _) => Task.FromResult(NewMessage());

    private static MimeMessage NewMessage()
    {
        var message = new MimeMessage { Subject = "Hello", Body = new TextPart("plain") { Text = "Body" } };
        message.From.Add(new MailboxAddress("Anna", "anna@example.org"));
        return message;
    }
}
