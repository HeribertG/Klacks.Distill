// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Graph;
using Microsoft.AspNetCore.WebUtilities;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The Graph client sends one GET on the fixed host, selects only id, webLink, parentFolderId and receivedDateTime, escapes the Message-ID for OData,
/// and turns every answer into a result kind; with several copies it asks for the well-known folder ids, Inbox first and Deleted
/// Items only when needed, and opens the Inbox copy, else one outside Deleted Items (owner decision of 2026-12-08); nothing contacts
/// Microsoft, and no token, Message-ID or link reaches the log (decision D14).
/// </summary>
[TestFixture]
public class MicrosoftGraphMailClientTests
{
    private const string AccessToken = "graph-access-marker-7a8b";
    private const string MessageId = "<o'brien.marker@example.org>";
    private const string WebLink = "https://outlook.live.com/owa/?ItemID=AQMk-weblink-marker&exvsurl=1&viewmodel=ReadMessageItem";
    private const string OtherLink = "https://outlook.live.com/owa/?ItemID=AQMk-other-marker&exvsurl=1&viewmodel=ReadMessageItem";
    private const string TrashLink = "https://outlook.live.com/owa/?ItemID=AQMk-trash-marker&exvsurl=1&viewmodel=ReadMessageItem";
    private const string InboxId = "AQMk-inbox";
    private const string TrashId = "AQMk-deleteditems";
    private const string ArchiveId = "AQMk-archive";
    private const int RetryAfterSeconds = 17;

    private LogCapture _logs = null!;

    [SetUp]
    public void SetUp() => _logs = new LogCapture();

    [Test]
    public async Task The_lookup_is_one_get_on_the_fixed_host_with_the_select_top_and_escaped_filter()
    {
        var handler = new FakeGraphHttpHandler(HttpStatusCode.OK, FakeGraphHttpHandler.Answer(WebLink));

        var result = await Client(handler).FindWebLinkAsync(AccessToken, MessageId, CancellationToken.None);

        result.Kind.ShouldBe(GraphWebLinkLookupKind.Found);
        result.WebLink.ShouldBe(WebLink);
        handler.Methods.ShouldBe([HttpMethod.Get]);
        var uri = handler.Uris.Single();
        uri.Scheme.ShouldBe(Uri.UriSchemeHttps);
        uri.Host.ShouldBe("graph.microsoft.com");
        uri.AbsolutePath.ShouldBe("/v1.0/me/messages");
        var query = QueryHelpers.ParseQuery(uri.Query);
        query.Keys.ShouldBe(["$select", "$top", "$filter"], ignoreOrder: true);
        query["$select"].ToString().ShouldBe("id,webLink,parentFolderId,receivedDateTime");
        query["$top"].ToString().ShouldBe("10");
        query["$filter"].ToString().ShouldBe("internetMessageId eq '<o''brien.marker@example.org>'");
        handler.Authorizations.Single().ShouldBe($"Bearer {AccessToken}");
        LogShowsNothingOfTheMail();
    }

    [Test]
    public async Task No_hit_is_not_found()
    {
        var handler = new FakeGraphHttpHandler(HttpStatusCode.OK, FakeGraphHttpHandler.Answer());

        (await Client(handler).FindWebLinkAsync(AccessToken, MessageId, CancellationToken.None)).Kind.ShouldBe(GraphWebLinkLookupKind.NotFound);
    }

    [Test]
    public async Task With_several_copies_the_inbox_copy_is_opened_after_one_folder_request()
    {
        var handler = new FakeGraphHttpHandler(
            HttpStatusCode.OK, FakeGraphHttpHandler.AnswerCopies((OtherLink, ArchiveId), (WebLink, InboxId), (TrashLink, TrashId)));
        handler.FolderIds["inbox"] = InboxId;
        handler.FolderIds["deleteditems"] = TrashId;

        var result = await Client(handler).FindWebLinkAsync(AccessToken, MessageId, CancellationToken.None);

        result.ShouldSatisfyAllConditions(
            () => result.Kind.ShouldBe(GraphWebLinkLookupKind.Found),
            () => result.WebLink.ShouldBe(WebLink));
        handler.Uris.Count.ShouldBe(2);
        handler.Uris[1].AbsolutePath.ShouldBe("/v1.0/me/mailFolders/inbox");
        QueryHelpers.ParseQuery(handler.Uris[1].Query).ShouldHaveSingleItem().ShouldSatisfyAllConditions(
            pair => pair.Key.ShouldBe("$select"), pair => pair.Value.ToString().ShouldBe("id"));
        handler.Methods.ShouldAllBe(method => method == HttpMethod.Get);
        handler.Authorizations.ShouldAllBe(authorization => authorization == $"Bearer {AccessToken}");
        LogShowsNothingOfTheMail();
    }

    [Test]
    public async Task Without_an_inbox_copy_the_first_copy_outside_deleted_items_is_opened()
    {
        var handler = new FakeGraphHttpHandler(
            HttpStatusCode.OK, FakeGraphHttpHandler.AnswerCopies((TrashLink, TrashId), (WebLink, ArchiveId), (OtherLink, ArchiveId)));
        handler.FolderIds["inbox"] = InboxId;
        handler.FolderIds["deleteditems"] = TrashId;

        var result = await Client(handler).FindWebLinkAsync(AccessToken, MessageId, CancellationToken.None);

        result.WebLink.ShouldBe(WebLink);
        handler.Uris.Select(uri => uri.AbsolutePath).ShouldBe(["/v1.0/me/messages", "/v1.0/me/mailFolders/inbox", "/v1.0/me/mailFolders/deleteditems"]);
    }

    [Test]
    public async Task When_every_copy_is_in_deleted_items_the_first_one_is_opened()
    {
        var handler = new FakeGraphHttpHandler(HttpStatusCode.OK, FakeGraphHttpHandler.AnswerCopies((TrashLink, TrashId), (WebLink, TrashId)));
        handler.FolderIds["inbox"] = InboxId;
        handler.FolderIds["deleteditems"] = TrashId;

        (await Client(handler).FindWebLinkAsync(AccessToken, MessageId, CancellationToken.None)).WebLink.ShouldBe(TrashLink);
    }

    [Test]
    public async Task Several_copies_stay_ambiguous_when_the_folders_cannot_be_read()
    {
        var handler = new FakeGraphHttpHandler(HttpStatusCode.OK, FakeGraphHttpHandler.AnswerCopies((WebLink, InboxId), (TrashLink, TrashId)));

        var result = await Client(handler).FindWebLinkAsync(AccessToken, MessageId, CancellationToken.None);

        result.Kind.ShouldBe(GraphWebLinkLookupKind.Ambiguous);
        result.WebLink.ShouldBeNull();
        handler.Uris.Count.ShouldBe(3);
        LogShowsNothingOfTheMail();
    }

    [TestCase(HttpStatusCode.Unauthorized, GraphWebLinkLookupKind.Unauthorized)]
    [TestCase(HttpStatusCode.Forbidden, GraphWebLinkLookupKind.Forbidden)]
    [TestCase(HttpStatusCode.TooManyRequests, GraphWebLinkLookupKind.RateLimited)]
    public async Task A_refused_folder_request_ends_the_lookup_with_its_kind(HttpStatusCode status, GraphWebLinkLookupKind expected)
    {
        var handler = new FakeGraphHttpHandler(
            HttpStatusCode.OK, FakeGraphHttpHandler.AnswerCopies((WebLink, InboxId), (TrashLink, TrashId)), TimeSpan.FromSeconds(RetryAfterSeconds))
        {
            FolderStatus = status,
        };

        var result = await Client(handler).FindWebLinkAsync(AccessToken, MessageId, CancellationToken.None);

        result.Kind.ShouldBe(expected);
        handler.Uris.Count.ShouldBe(2);
        if (expected == GraphWebLinkLookupKind.RateLimited)
        {
            result.RetryAfterSeconds.ShouldBe(RetryAfterSeconds);
        }
    }

    [Test]
    public async Task Of_two_inbox_copies_the_oldest_received_is_opened_whatever_the_answer_order()
    {
        var handler = new FakeGraphHttpHandler(
            HttpStatusCode.OK,
            FakeGraphHttpHandler.AnswerDatedCopies(
                (OtherLink, InboxId, "2026-12-08T09:00:00Z"), (WebLink, InboxId, "2026-12-01T09:00:00Z")));
        handler.FolderIds["inbox"] = InboxId;

        (await Client(handler).FindWebLinkAsync(AccessToken, MessageId, CancellationToken.None)).WebLink.ShouldBe(WebLink);
    }

    [Test]
    public async Task Copies_without_a_web_link_are_left_aside()
    {
        var handler = new FakeGraphHttpHandler(HttpStatusCode.OK, """{"value":[{"id":"x"},{"id":"y","webLink":"https://outlook.live.com/owa/?ItemID=y"}]}""");

        var result = await Client(handler).FindWebLinkAsync(AccessToken, MessageId, CancellationToken.None);

        result.WebLink.ShouldBe("https://outlook.live.com/owa/?ItemID=y");
        handler.Uris.Count.ShouldBe(1);
    }

    [TestCase("""{"value":[{"id":"x"}]}""")]
    [TestCase("""{"value":[{"id":"x","webLink":""}]}""")]
    [TestCase("""{"value":{}}""")]
    [TestCase("""[]""")]
    [TestCase("<html>Bad gateway</html>")]
    public async Task An_unusable_answer_is_unavailable(string body)
    {
        var handler = new FakeGraphHttpHandler(HttpStatusCode.OK, body);

        (await Client(handler).FindWebLinkAsync(AccessToken, MessageId, CancellationToken.None)).Kind.ShouldBe(GraphWebLinkLookupKind.Unavailable);
    }

    [TestCase(HttpStatusCode.Unauthorized, GraphWebLinkLookupKind.Unauthorized)]
    [TestCase(HttpStatusCode.Forbidden, GraphWebLinkLookupKind.Forbidden)]
    [TestCase(HttpStatusCode.InternalServerError, GraphWebLinkLookupKind.Unavailable)]
    [TestCase(HttpStatusCode.ServiceUnavailable, GraphWebLinkLookupKind.Unavailable)]
    [TestCase(HttpStatusCode.Found, GraphWebLinkLookupKind.Unavailable)]
    [TestCase(HttpStatusCode.NotFound, GraphWebLinkLookupKind.Unavailable)]
    public async Task A_server_error_a_timeout_or_a_network_failure_is_unavailable(HttpStatusCode status, GraphWebLinkLookupKind expected)
    {
        var handler = new FakeGraphHttpHandler(status, """{"error":{"code":"x","message":"error-text-marker"}}""");

        (await Client(handler).FindWebLinkAsync(AccessToken, MessageId, CancellationToken.None)).Kind.ShouldBe(expected);
        string.Join("\n", _logs.AllText).ShouldNotContain("error-text-marker");
    }

    [Test]
    public async Task A_network_failure_is_unavailable()
    {
        var client = Client(new ThrowingHttpMessageHandler(new HttpRequestException("network down")));

        (await client.FindWebLinkAsync(AccessToken, MessageId, CancellationToken.None)).Kind.ShouldBe(GraphWebLinkLookupKind.Unavailable);
        LogShowsNothingOfTheMail();
    }

    [Test]
    public async Task A_429_is_rate_limited_with_its_retry_after()
    {
        var handler = new FakeGraphHttpHandler(HttpStatusCode.TooManyRequests, "{}", TimeSpan.FromSeconds(RetryAfterSeconds));

        var result = await Client(handler).FindWebLinkAsync(AccessToken, MessageId, CancellationToken.None);

        result.Kind.ShouldBe(GraphWebLinkLookupKind.RateLimited);
        result.RetryAfterSeconds.ShouldBe(RetryAfterSeconds);
        handler.Methods.Count.ShouldBe(1);
    }

    [Test]
    public async Task A_429_without_retry_after_has_none()
    {
        var handler = new FakeGraphHttpHandler(HttpStatusCode.TooManyRequests, "{}");

        (await Client(handler).FindWebLinkAsync(AccessToken, MessageId, CancellationToken.None)).RetryAfterSeconds.ShouldBeNull();
    }

    [TestCase("not an id")]
    [TestCase("")]
    public async Task A_malformed_message_id_is_not_found_without_a_request(string messageId)
    {
        var handler = new FakeGraphHttpHandler(HttpStatusCode.OK, FakeGraphHttpHandler.Answer(WebLink));

        (await Client(handler).FindWebLinkAsync(AccessToken, messageId, CancellationToken.None)).Kind.ShouldBe(GraphWebLinkLookupKind.NotFound);
        handler.Uris.ShouldBeEmpty();
    }

    [Test]
    public async Task A_cancellation_by_the_caller_propagates()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        var client = Client(new FakeGraphHttpHandler(HttpStatusCode.OK, FakeGraphHttpHandler.Answer(WebLink)));

        await Should.ThrowAsync<OperationCanceledException>(() => client.FindWebLinkAsync(AccessToken, MessageId, cancelled.Token));
    }

    [Test]
    public async Task A_request_the_shape_check_refuses_is_never_sent()
    {
        var handler = new FakeGraphHttpHandler(HttpStatusCode.OK, FakeGraphHttpHandler.Answer(WebLink));
        var client = Client(handler, _ => false);

        var refused = await Should.ThrowAsync<InvalidOperationException>(
            () => client.FindWebLinkAsync(AccessToken, MessageId, CancellationToken.None));

        handler.Uris.ShouldBeEmpty();
        refused.Message.ShouldNotContain("marker");
    }

    [Test]
    public async Task The_shape_check_sees_exactly_the_request_that_is_sent()
    {
        var handler = new FakeGraphHttpHandler(HttpStatusCode.OK, FakeGraphHttpHandler.Answer(WebLink));
        var checkedUris = new List<Uri>();
        var client = Client(handler, request =>
        {
            checkedUris.Add(request.RequestUri!);
            return GraphRequestShape.IsAllowed(request);
        });

        (await client.FindWebLinkAsync(AccessToken, MessageId, CancellationToken.None)).Kind.ShouldBe(GraphWebLinkLookupKind.Found);

        checkedUris.ShouldBe(handler.Uris);
        checkedUris.Count.ShouldBe(1);
    }

    private MicrosoftGraphMailClient Client(HttpMessageHandler handler)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(handler, disposeHandler: false));
        return new MicrosoftGraphMailClient(factory, new CapturingLogger<MicrosoftGraphMailClient>(_logs));
    }

    private MicrosoftGraphMailClient Client(HttpMessageHandler handler, Func<HttpRequestMessage, bool> isAllowedRequest)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(handler, disposeHandler: false));
        return new MicrosoftGraphMailClient(factory, new CapturingLogger<MicrosoftGraphMailClient>(_logs), isAllowedRequest);
    }

    private void LogShowsNothingOfTheMail() => string.Join("\n", _logs.AllText).ShouldNotContain("marker");
}
