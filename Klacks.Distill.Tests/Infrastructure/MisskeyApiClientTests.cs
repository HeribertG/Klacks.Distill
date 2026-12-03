// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Mime;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Misskey;
using Klacks.Distill.Api.Infrastructure.Network;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// Runs the Misskey client against the fake server on a test host, behind the real guard of its allow-list; nothing leaves the
/// process. Every failing call also checks that no token, host, session, id or text reaches the log.
/// </summary>
[TestFixture]
public class MisskeyApiClientTests
{
    private const string Host = "misskey.example";
    private const string Token = "abcdefghij0123456789ABCDEFGHIJ01";
    private const string Session = "6f1c2d3e-4a5b-4c6d-8e7f-0a1b2c3d4e5f";
    private const string TextMarker = "note-text-marker-3b9d";
    private const string Own = MisskeyTestJson.OwnUserId;
    private const string NoteId = "9n00000001";
    private const string MessageId = "9c00000001";
    private const string MetaPath = "api/meta";
    private const string CheckPath = "api/miauth/" + Session + "/check";
    private const string ListPath = "api/i/notifications";
    private const string ChatPath = "api/chat/history";
    private const string NotePath = "api/notes/show";
    private const string MessagePath = "api/chat/messages/show";
    private const int RetryAfterSeconds = 23;

    private static readonly Guid AccountId = Guid.Parse("55555555-5555-5555-5555-555555555555");

    private FakeMisskeyHttpHandler _server = null!;
    private LogCapture _logs = null!;

    [SetUp]
    public void SetUp()
    {
        _server = new FakeMisskeyHttpHandler();
        _logs = new LogCapture();
    }

    [TearDown]
    public void TearDown() => _server.Dispose();

    [Test]
    public async Task Every_list_body_carries_mark_as_read_false_and_exactly_the_three_types()
    {
        _server.OnJson(ListPath, MisskeyTestJson.List());
        var client = CreateClient();

        await client.ListAsync(AccountId, Host, Token, null, null, 50, Own, CancellationToken.None);
        await client.ListAsync(AccountId, Host, Token, "9a00000001", null, 50, Own, CancellationToken.None);
        await client.ListAsync(AccountId, Host, Token, "9a00000001", "9a00000009", 1, Own, CancellationToken.None);

        _server.Requests.Count.ShouldBe(3);
        foreach (var request in _server.Requests)
        {
            request.HttpMethod.ShouldBe(HttpMethod.Post);
            request.Path.ShouldBe(ListPath);
            request.Query.ShouldBeEmpty();
            using var body = JsonDocument.Parse(request.Body);
            body.RootElement.GetProperty("markAsRead").ValueKind.ShouldBe(JsonValueKind.False);
            body.RootElement.GetProperty("includeTypes").EnumerateArray().Select(type => type.GetString()).ShouldBe(["mention", "reply", "quote"]);
            body.RootElement.EnumerateObject().Select(property => property.Name).ShouldContain("limit");
            body.RootElement.EnumerateObject().Select(property => property.Name).ShouldNotContain("excludeTypes");
        }
    }

    [TestCase("""{"limit":50,"includeTypes":["mention","reply","quote"]}""")]
    [TestCase("""{"limit":50,"markAsRead":true,"includeTypes":["mention","reply","quote"]}""")]
    [TestCase("""{"limit":50,"markAsRead":false,"markAsRead":true,"includeTypes":["mention","reply","quote"]}""")]
    [TestCase("""{"limit":50,"markAsRead":false,"includeTypes":["mention","reply","quote","reaction"]}""")]
    [TestCase("""{"limit":50,"markAsRead":false,"includeTypes":["mention","reply","quote"],"i":"abcdefghij0123456789ABCDEFGHIJ01"}""")]
    public async Task A_list_body_that_is_not_the_exact_shape_never_leaves_the_client(string json)
    {
        using var http = GuardedHttpClient();
        using var content = new StringContent(json, Encoding.UTF8, MediaTypeNames.Application.Json);

        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(
            () => http.PostAsync(new Uri($"https://{Host}/{ListPath}"), content));

        _server.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_get_a_query_or_another_path_never_leaves_the_client()
    {
        using var http = GuardedHttpClient();

        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(() => http.GetAsync(new Uri($"https://{Host}/{ListPath}")));
        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(
            () => http.PostAsync(new Uri($"https://{Host}/{ListPath}?markAsRead=true"), JsonBody("""{"limit":1,"markAsRead":false,"includeTypes":["mention","reply","quote"]}""")));
        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(
            () => http.PostAsync(new Uri($"https://{Host}/api/i"), JsonBody("{}")));
        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(
            () => http.PostAsync(new Uri($"https://{Host}/api/chat/messages/user-timeline"), JsonBody("{}")));

        _server.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task The_token_is_only_in_the_bearer_header_never_in_a_body()
    {
        _server.OnJson(ListPath, MisskeyTestJson.List());
        _server.OnJson(ChatPath, MisskeyTestJson.Chat());
        _server.OnJson(NotePath, MisskeyTestJson.NoteNode(NoteId).ToJsonString());
        _server.OnJson(MessagePath, MisskeyTestJson.ChatMessageNode(MessageId).ToJsonString());
        var client = CreateClient();

        await client.ListAsync(AccountId, Host, Token, null, null, 50, Own, CancellationToken.None);
        await client.ChatHistoryAsync(AccountId, Host, Token, 20, Own, CancellationToken.None);
        await client.NoteAsync(AccountId, Host, Token, Own, NoteId, CancellationToken.None);
        await client.ChatMessageAsync(AccountId, Host, Token, Own, MessageId, CancellationToken.None);

        _server.Requests.Count.ShouldBe(4);
        foreach (var request in _server.Requests)
        {
            request.AuthorizationScheme.ShouldBe("Bearer");
            request.AuthorizationParameter.ShouldBe(Token);
            request.Body.ShouldNotContain(Token);
            request.Uri.ToString().ShouldNotContain(Token);
            using var body = JsonDocument.Parse(request.Body);
            body.RootElement.EnumerateObject().Select(property => property.Name).ShouldNotContain("i");
        }
    }

    [Test]
    public async Task Meta_and_check_never_carry_an_authorization_header()
    {
        _server.OnJson(MetaPath, MisskeyTestJson.Meta());
        _server.OnJson(CheckPath, MisskeyTestJson.CheckPending());
        var client = CreateClient();

        await client.MetaAsync(Host, CancellationToken.None);
        await client.CheckAsync(Host, Session, CancellationToken.None);

        _server.Requests.Count.ShouldBe(2);
        foreach (var request in _server.Requests)
        {
            request.HttpMethod.ShouldBe(HttpMethod.Post);
            request.AuthorizationScheme.ShouldBeNull();
            request.Headers.ShouldNotContainKey("Authorization");
        }

        _server.RequestsFor(MetaPath).Single().Body.ShouldBe("""{"detail":false}""");
        _server.RequestsFor(CheckPath).Single().Body.ShouldBeEmpty();
        _server.RequestsFor(CheckPath).Single().Headers.ShouldNotContainKey("Content-Type");
    }

    [Test]
    public async Task Since_and_until_are_sent_together_only_when_asked()
    {
        _server.OnJson(ListPath, MisskeyTestJson.List());
        var client = CreateClient();

        await client.ListAsync(AccountId, Host, Token, null, null, 50, Own, CancellationToken.None);
        await client.ListAsync(AccountId, Host, Token, "9a00000001", null, 50, Own, CancellationToken.None);
        await client.ListAsync(AccountId, Host, Token, null, "9a00000009", 50, Own, CancellationToken.None);
        await client.ListAsync(AccountId, Host, Token, "9a00000001", "9a00000009", 50, Own, CancellationToken.None);

        var keys = _server.Requests
            .Select(request => JsonDocument.Parse(request.Body).RootElement.EnumerateObject().Select(property => property.Name)
                .Where(name => name is "sinceId" or "untilId").OrderBy(name => name, StringComparer.Ordinal).ToList())
            .ToList();
        keys[0].ShouldBeEmpty();
        keys[1].ShouldBe(["sinceId"]);
        keys[2].ShouldBe(["untilId"]);
        keys[3].ShouldBe(["sinceId", "untilId"]);
        _server.Requests[3].Body.ShouldContain("\"sinceId\":\"9a00000001\"");
        _server.Requests[3].Body.ShouldContain("\"untilId\":\"9a00000009\"");
    }

    [Test]
    public async Task The_chat_history_body_is_limit_and_room_false()
    {
        _server.OnJson(ChatPath, MisskeyTestJson.Chat());

        await CreateClient().ChatHistoryAsync(AccountId, Host, Token, 20, Own, CancellationToken.None);

        using var body = JsonDocument.Parse(_server.Requests.Single().Body);
        body.RootElement.EnumerateObject().Select(property => property.Name).OrderBy(name => name, StringComparer.Ordinal).ShouldBe(["limit", "room"]);
        body.RootElement.GetProperty("limit").GetInt32().ShouldBe(20);
        body.RootElement.GetProperty("room").ValueKind.ShouldBe(JsonValueKind.False);
    }

    [TestCase(HttpStatusCode.Unauthorized, NetworkCallKind.SignInRequired)]
    [TestCase(HttpStatusCode.Forbidden, NetworkCallKind.Forbidden)]
    [TestCase(HttpStatusCode.TooManyRequests, NetworkCallKind.RateLimited)]
    public async Task A_401_is_sign_in_required_a_403_forbidden_a_429_rate_limited_with_retry_after(HttpStatusCode status, NetworkCallKind kind)
    {
        var headers = new Dictionary<string, string> { ["Retry-After"] = "23" };
        _server.On(ListPath, _ => new FakeHttpAnswer(status, """{"error":{"message":"x","code":"X","id":"1","kind":"client"}}""", Headers: headers));

        var result = await CreateClient().ListAsync(AccountId, Host, Token, null, null, 50, Own, CancellationToken.None);

        result.Kind.ShouldBe(kind);
        result.RetryAfterSeconds.ShouldBe(kind == NetworkCallKind.RateLimited ? (int?)RetryAfterSeconds : null);
        LogShowsNoContent();
    }

    [TestCase(HttpStatusCode.InternalServerError)]
    [TestCase(HttpStatusCode.BadRequest)]
    [TestCase(HttpStatusCode.BadGateway)]
    [TestCase(HttpStatusCode.NotFound)]
    public async Task A_500_a_400_or_a_404_is_failed(HttpStatusCode status)
    {
        _server.On(ListPath, _ => FakeHttpAnswer.WithStatus(status));

        (await CreateClient().ListAsync(AccountId, Host, Token, null, null, 50, Own, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);
        LogShowsNoContent();
    }

    [Test]
    public async Task A_404_on_meta_is_not_misskey_and_a_500_is_unavailable()
    {
        _server.Enqueue(MetaPath, FakeHttpAnswer.WithStatus(HttpStatusCode.NotFound));
        _server.Enqueue(MetaPath, FakeHttpAnswer.WithStatus(HttpStatusCode.InternalServerError));
        _server.Enqueue(MetaPath, FakeHttpAnswer.WithStatus(HttpStatusCode.NotFound));
        var client = CreateClient();

        (await client.ProbeAsync(Host, CancellationToken.None)).Kind.ShouldBe(MisskeyProbeKind.NotMisskey);
        (await client.ProbeAsync(Host, CancellationToken.None)).Kind.ShouldBe(MisskeyProbeKind.Unavailable);
        (await client.MetaAsync(Host, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);
        LogShowsNoContent();
    }

    [TestCase(HttpStatusCode.Found)]
    [TestCase(HttpStatusCode.MovedPermanently)]
    public async Task A_redirect_or_html_is_failed(HttpStatusCode status)
    {
        var headers = new Dictionary<string, string> { ["Location"] = "https://evil.example/" + ListPath };
        _server.Enqueue(ListPath, FakeHttpAnswer.WithStatus(status, headers));
        _server.Enqueue(ListPath, new FakeHttpAnswer(HttpStatusCode.OK, "<html>" + TextMarker + "</html>", "text/html"));
        var client = CreateClient();

        (await client.ListAsync(AccountId, Host, Token, null, null, 50, Own, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);
        (await client.ListAsync(AccountId, Host, Token, null, null, 50, Own, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);

        _server.Requests.Count.ShouldBe(2);
        _server.Requests.ShouldAllBe(request => request.Uri.Host == Host);
        LogShowsNoContent();
    }

    [Test]
    public async Task A_list_answer_that_is_not_an_array_is_failed()
    {
        _server.Enqueue(ListPath, FakeHttpAnswer.Json("{}"));
        _server.Enqueue(ListPath, FakeHttpAnswer.Json("null"));
        var client = CreateClient();

        (await client.ListAsync(AccountId, Host, Token, null, null, 50, Own, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);
        (await client.ListAsync(AccountId, Host, Token, null, null, 50, Own, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);
    }

    [Test]
    public async Task A_list_answer_is_mapped_into_a_page()
    {
        _server.OnJson(
            ListPath,
            MisskeyTestJson.List(
                MisskeyTestJson.NotificationNode("9a00000001", "mention", MisskeyTestJson.NoteNode(NoteId, text: TextMarker)),
                MisskeyTestJson.NotificationNode("9a00000002", "reaction")));

        var result = await CreateClient().ListAsync(AccountId, Host, Token, null, null, 50, Own, CancellationToken.None);

        result.IsOk.ShouldBeTrue();
        result.Value.Items.Single().ItemId.ShouldBe(NoteId);
        result.Value.SeenIds.ShouldBe(["9a00000001", "9a00000002"]);
        result.Value.RawCount.ShouldBe(2);
        result.Value.ToString().ShouldNotContain(TextMarker);
    }

    [Test]
    public async Task A_chat_answer_is_mapped_into_a_page()
    {
        _server.OnJson(
            ChatPath,
            MisskeyTestJson.Chat(MisskeyTestJson.ChatMessageNode(MessageId, text: TextMarker), MisskeyTestJson.ChatMessageNode("9c00000002", fromUserId: Own)));

        var result = await CreateClient().ChatHistoryAsync(AccountId, Host, Token, 20, Own, CancellationToken.None);

        result.IsOk.ShouldBeTrue();
        result.Value.Items.Single().Id.ShouldBe(MessageId);
        result.Value.SeenIds.ShouldBe([MessageId, "9c00000002"]);
        result.Value.ToString().ShouldNotContain(TextMarker);
    }

    [Test]
    public async Task A_note_is_read_by_its_id_and_the_answer_must_be_that_note()
    {
        _server.Enqueue(NotePath, FakeHttpAnswer.Json(MisskeyTestJson.NoteNode(NoteId, text: TextMarker).ToJsonString()));
        _server.Enqueue(NotePath, FakeHttpAnswer.Json(MisskeyTestJson.NoteNode("9n00000002").ToJsonString()));
        _server.Enqueue(NotePath, FakeHttpAnswer.Json(MisskeyTestJson.NoteNode(NoteId, userId: Own).ToJsonString()));
        _server.Enqueue(NotePath, FakeHttpAnswer.Json("[]"));
        var client = CreateClient();

        var found = await client.NoteAsync(AccountId, Host, Token, Own, NoteId, CancellationToken.None);
        found.IsOk.ShouldBeTrue();
        found.Value.Id.ShouldBe(NoteId);
        found.Value.ItemId.ShouldBe(NoteId);
        found.Value.Text.ShouldBe(TextMarker);
        (await client.NoteAsync(AccountId, Host, Token, Own, NoteId, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);
        (await client.NoteAsync(AccountId, Host, Token, Own, NoteId, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);
        (await client.NoteAsync(AccountId, Host, Token, Own, NoteId, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);

        _server.Requests.ShouldAllBe(request => request.Body == $"{{\"noteId\":\"{NoteId}\"}}");
    }

    [Test]
    public async Task A_chat_message_is_read_by_its_id_and_the_answer_must_be_that_message()
    {
        _server.Enqueue(MessagePath, FakeHttpAnswer.Json(MisskeyTestJson.ChatMessageNode(MessageId, text: TextMarker).ToJsonString()));
        _server.Enqueue(MessagePath, FakeHttpAnswer.Json(MisskeyTestJson.ChatMessageNode("9c00000002").ToJsonString()));
        _server.Enqueue(MessagePath, FakeHttpAnswer.Json(MisskeyTestJson.ChatMessageNode(MessageId, fromUserId: Own).ToJsonString()));
        _server.Enqueue(MessagePath, FakeHttpAnswer.WithStatus(HttpStatusCode.BadRequest));
        var client = CreateClient();

        var found = await client.ChatMessageAsync(AccountId, Host, Token, Own, MessageId, CancellationToken.None);
        found.IsOk.ShouldBeTrue();
        found.Value.Id.ShouldBe(MessageId);
        found.Value.Text.ShouldBe(TextMarker);
        (await client.ChatMessageAsync(AccountId, Host, Token, Own, MessageId, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);
        (await client.ChatMessageAsync(AccountId, Host, Token, Own, MessageId, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);
        (await client.ChatMessageAsync(AccountId, Host, Token, Own, MessageId, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);

        _server.Requests.ShouldAllBe(request => request.Body == $"{{\"messageId\":\"{MessageId}\"}}");
    }

    [Test]
    public async Task A_malformed_host_token_session_id_or_limit_is_failed_without_sending()
    {
        var client = CreateClient();

        (await client.ListAsync(AccountId, "Misskey.Example", Token, null, null, 50, Own, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);
        (await client.ListAsync(AccountId, "https://misskey.example/", Token, null, null, 50, Own, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);
        (await client.ListAsync(AccountId, "127.0.0.1", Token, null, null, 50, Own, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);
        (await client.ListAsync(AccountId, Host, "short", null, null, 50, Own, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.SignInRequired);
        (await client.ListAsync(AccountId, Host, Token + "x", null, null, 50, Own, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.SignInRequired);
        (await client.ListAsync(AccountId, Host, Token, "bad id", null, 50, Own, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);
        (await client.ListAsync(AccountId, Host, Token, null, "9a0000000\n", 50, Own, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);
        (await client.ListAsync(AccountId, Host, Token, null, null, 7, Own, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);
        (await client.ChatHistoryAsync(AccountId, Host, Token, 21, Own, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);
        (await client.ChatHistoryAsync(AccountId, Host, Token, 0, Own, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);
        (await client.NoteAsync(AccountId, Host, Token, Own, "bad", CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);
        (await client.ChatMessageAsync(AccountId, Host, Token, Own, "bad", CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);
        (await client.CheckAsync(Host, "not-a-session", CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);
        (await client.CheckAsync(Host, Session.ToUpperInvariant(), CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);
        (await client.CheckAsync("Misskey.Example", Session, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);
        (await client.MetaAsync("misskey", CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);

        _server.Requests.ShouldBeEmpty();
        LogShowsNoContent();
    }

    [Test]
    public async Task The_meta_probe_gives_the_cleaned_name_and_the_version_of_a_server_on_the_same_host()
    {
        _server.OnJson(MetaPath, MisskeyTestJson.Meta(version: "2025.4.0", uri: "https://misskey.example", name: "Name​plate " + new string('n', 100)));

        var result = await CreateClient().MetaAsync(Host, CancellationToken.None);

        result.IsOk.ShouldBeTrue();
        result.Value.Version.ShouldBe("2025.4.0");
        result.Value.Name.Length.ShouldBe(80);
        result.Value.Name.ShouldStartWith("Nameplate n");
        result.Value.ToString().ShouldNotContain("Nameplate");
    }

    [Test]
    public async Task The_meta_probe_without_a_name_has_an_empty_name()
    {
        _server.OnJson(MetaPath, MisskeyTestJson.Meta(name: null));

        var result = await CreateClient().MetaAsync(Host, CancellationToken.None);

        result.IsOk.ShouldBeTrue();
        result.Value.Name.ShouldBeEmpty();
    }

    [TestCase(null, "https://misskey.example", "missing version")]
    [TestCase("2025.4.0", null, "missing uri")]
    [TestCase("2025.4.0", "https://other.example", "other host")]
    [TestCase("2025.4.0", "http://misskey.example", "http scheme")]
    [TestCase("2025.4.0", "not a uri", "not a uri")]
    [TestCase("12345678901234567890123456789012345678901234567890123456789012345", "https://misskey.example", "65-character version")]
    public async Task The_meta_probe_needs_version_and_a_uri_on_the_same_host(string? version, string? uri, string reason)
    {
        _server.OnJson(MetaPath, MisskeyTestJson.Meta(version, uri));

        var result = await CreateClient().MetaAsync(Host, CancellationToken.None);

        result.Kind.ShouldBe(NetworkCallKind.Failed, reason);
    }

    [Test]
    public async Task A_meta_version_that_is_a_number_or_an_answer_that_is_not_an_object_is_failed()
    {
        _server.Enqueue(MetaPath, FakeHttpAnswer.Json("""{"version":2025,"uri":"https://misskey.example"}"""));
        _server.Enqueue(MetaPath, FakeHttpAnswer.Json("[]"));
        var client = CreateClient();

        (await client.MetaAsync(Host, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);
        (await client.MetaAsync(Host, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);
    }

    [Test]
    public async Task The_check_maps_ok_false_to_null_and_ok_true_to_the_answer()
    {
        _server.Enqueue(CheckPath, FakeHttpAnswer.Json(MisskeyTestJson.CheckPending()));
        _server.Enqueue(CheckPath, FakeHttpAnswer.Json(MisskeyTestJson.CheckOk(username: "ow​ner")));
        var client = CreateClient();

        var pending = await client.CheckAsync(Host, Session, CancellationToken.None);
        var done = await client.CheckAsync(Host, Session, CancellationToken.None);

        pending.Kind.ShouldBe(NetworkCallKind.Ok);
        pending.Value.ShouldBeNull();
        done.IsOk.ShouldBeTrue();
        done.Value.Token.ShouldBe(Token);
        done.Value.UserId.ShouldBe(Own);
        done.Value.UserName.ShouldBe("owner");
        done.Value.ToString().ShouldNotContain(Token);
        done.Value.ToString().ShouldNotContain(Own);
        done.Value.ToString().ShouldNotContain("owner");
    }

    [TestCase("0123456789abcdef", "a 16-character token of the web client")]
    [TestCase("abcdefghij0123456789ABCDEFGHIJ012", "33 characters")]
    [TestCase("abcdefghij0123456789ABCDEFGHIJ0", "31 characters")]
    [TestCase("abcdefghij0123456789ABCDEFGHI-01", "a dash")]
    [TestCase("abcdefghij0123456789ABCDEFGHIJ0\n", "a trailing line break")]
    [TestCase(null, "no token")]
    public async Task A_check_answer_with_a_16_character_or_malformed_token_is_failed(string? token, string reason)
    {
        _server.OnJson(CheckPath, MisskeyTestJson.CheckOk(token: token));

        var result = await CreateClient().CheckAsync(Host, Session, CancellationToken.None);

        result.Kind.ShouldBe(NetworkCallKind.Failed, reason);
        result.Value.ShouldBeNull();
        LogShowsNoContent();
    }

    [TestCase("other.example", Own, "owner", "a remote user")]
    [TestCase(null, "bad id", "owner", "a malformed user id")]
    [TestCase(null, null, "owner", "no user id")]
    [TestCase(null, Own, "   ", "an empty user name")]
    [TestCase(null, Own, null, "no user name")]
    public async Task A_check_answer_for_a_remote_user_or_without_a_valid_identity_is_failed(string? host, string? userId, string? userName, string reason)
    {
        _server.OnJson(CheckPath, MisskeyTestJson.CheckOk(userId: userId, username: userName, host: host));

        var result = await CreateClient().CheckAsync(Host, Session, CancellationToken.None);

        result.Kind.ShouldBe(NetworkCallKind.Failed, reason);
        LogShowsNoContent();
    }

    [TestCase("""{"ok":"true","token":"abcdefghij0123456789ABCDEFGHIJ01"}""")]
    [TestCase("""{"token":"abcdefghij0123456789ABCDEFGHIJ01"}""")]
    [TestCase("""{"ok":true,"token":"abcdefghij0123456789ABCDEFGHIJ01"}""")]
    [TestCase("[]")]
    public async Task A_check_answer_that_is_not_the_documented_shape_is_failed(string json)
    {
        _server.OnJson(CheckPath, json);

        (await CreateClient().CheckAsync(Host, Session, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);
    }

    [Test]
    public async Task A_429_on_the_check_carries_retry_after()
    {
        _server.On(CheckPath, _ => FakeHttpAnswer.WithStatus(HttpStatusCode.TooManyRequests, new Dictionary<string, string> { ["Retry-After"] = "23" }));

        var result = await CreateClient().CheckAsync(Host, Session, CancellationToken.None);

        result.Kind.ShouldBe(NetworkCallKind.RateLimited);
        result.RetryAfterSeconds.ShouldBe(RetryAfterSeconds);
    }

    [Test]
    public async Task A_cancellation_by_the_caller_propagates()
    {
        _server.OnJson(ListPath, MisskeyTestJson.List());
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(
            () => CreateClient().ListAsync(AccountId, Host, Token, null, null, 50, Own, cancelled.Token));
    }

    [Test]
    public async Task The_log_of_a_failed_call_names_the_route_and_the_account_only()
    {
        _server.On(ListPath, _ => FakeHttpAnswer.WithStatus(HttpStatusCode.InternalServerError));

        await CreateClient().ListAsync(AccountId, Host, Token, "9a00000001", null, 50, Own, CancellationToken.None);

        _logs.Messages.ShouldNotBeEmpty();
        _logs.Messages.ShouldAllBe(message => message.Contains(AccountId.ToString()) && message.Contains("list"));
        LogShowsNoContent();
    }

    private static StringContent JsonBody(string json) => new(json, Encoding.UTF8, MediaTypeNames.Application.Json);

    private void LogShowsNoContent()
    {
        var logged = string.Join("\n", _logs.AllText);
        logged.ShouldNotContain(Host);
        logged.ShouldNotContain(Token);
        logged.ShouldNotContain(Session);
        logged.ShouldNotContain(TextMarker);
        logged.ShouldNotContain(Own);
        logged.ShouldNotContain(NoteId);
        logged.ShouldNotContain(MessageId);
    }

    private HttpClient GuardedHttpClient()
    {
        var guard = new ReadOnlyRequestGuardHandler(MisskeyApiPaths.AllowList, MisskeyApiPaths.NoQueryKeys) { InnerHandler = _server };
        var http = new HttpClient(guard, disposeHandler: false);
        NetworkHttpClientSetup.ApplyDefaultHeaders(http, MisskeyApiConstants.ClientOptions);
        return http;
    }

    private MisskeyApiClient CreateClient()
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => GuardedHttpClient());
        return new MisskeyApiClient(factory, MisskeyApiConstants.ClientOptions, new CapturingLogger<MisskeyApiClient>(_logs));
    }
}
