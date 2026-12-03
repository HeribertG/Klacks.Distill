// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Mime;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Misskey;
using Klacks.Distill.Api.Infrastructure.Network;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using static Klacks.Distill.Tests.Integration.MisskeyPipelineRig;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// A pass over a Misskey account and a MiAuth authorisation in every path (success, refused token, other 403, 429, 500, redirect, an
/// answer that is not JSON, an address that is private, an exception whose message carries every marker, a stored host that is not in
/// its normalised form, the time limit, a body the guard refuses, a malformed or failing check answer, a token that lacks a permission):
/// no log line of any component and no answer of the application holds the server host, a user name, the token, the session, a note
/// or chat text or an id, and the account's error is one of the fixed constants. After a success no column of the reference, note and
/// cursor tables holds a text or the token.
/// </summary>
[TestFixture]
public class MisskeyLogLeakTests
{
    private const string HostMarker = "marker-host-7f3a.example";
    private const string UppercaseHost = "Marker-Host-7f3a.example";
    private const string PrivateHost = "192.168.1.10";
    private const string TokenMarker = "TokenMarker7b8c0123456789ABCDEFG";
    private const string UserMarker = "UserMarker7b8c";
    private const string AuthorMarker = "AuthorMarker7b8c";
    private const string ServerNameMarker = "ServerNameMarker7b8c";
    private const string TextMarker = "text-marker-7b8c";
    private const string ChatTextMarker = "chat-marker-7b8c";
    private const string NotificationIdMarker = "9a7771234567";
    private const string NoteIdMarker = "9n8881234567";
    private const string ChatIdMarker = "9c6661234567";
    private const string StateCreated = "created";
    private const string RetryAfterHeader = "Retry-After";
    private const string RetryAfterValue = "30";
    private const string UnusableAnswer = "not json at all";
    private const int IntervalSeconds = 5;
    private const int LifetimeSeconds = 600;

    private static readonly string[] ReadMarkers =
    [
        TokenMarker, HostMarker, UserMarker, AuthorMarker, TextMarker, ChatTextMarker, NotificationIdMarker, NoteIdMarker, ChatIdMarker,
        MisskeyPipelineRig.OwnId, MisskeyTestJson.SenderId,
    ];

    private static readonly string[] Tables = ["message_ref", "message_note", "chat_cursor"];

    private static readonly string[] AllErrors =
    [
        SourceAccountErrors.SignInRequired, SourceAccountErrors.MisskeyRateLimited, SourceAccountErrors.MisskeyUnavailable,
        SourceAccountErrors.MisskeyTimeLimit,
    ];

    public enum ReadPath
    {
        Success,
        TokenRefused,
        OtherForbidden,
        RateLimited,
        ServerError,
        Redirect,
        NotJson,
        Exception,
        InvalidHost,
        PrivateAddress,
        TimeLimit,
        ChatForbidden,
    }

    public enum AuthPath
    {
        Success,
        MetaNotFound,
        MetaRateLimited,
        MetaServerError,
        MetaRedirect,
        MetaNotJson,
        MetaException,
        MetaNotMisskey,
        PrivateAddress,
        CheckMalformed,
        CheckServerError,
        NotApproved,
        ProbeForbidden,
        ProbeRefused,
        ProbeRateLimited,
    }

    [SetUp]
    public async Task SetUp() => await TestDatabase.ResetAsync();

    [TestCase(ReadPath.Success, null)]
    [TestCase(ReadPath.TokenRefused, SourceAccountErrors.SignInRequired)]
    [TestCase(ReadPath.OtherForbidden, SourceAccountErrors.MisskeyUnavailable)]
    [TestCase(ReadPath.RateLimited, SourceAccountErrors.MisskeyRateLimited)]
    [TestCase(ReadPath.ServerError, SourceAccountErrors.MisskeyUnavailable)]
    [TestCase(ReadPath.Redirect, SourceAccountErrors.MisskeyUnavailable)]
    [TestCase(ReadPath.NotJson, SourceAccountErrors.MisskeyUnavailable)]
    [TestCase(ReadPath.Exception, SourceAccountErrors.MisskeyUnavailable)]
    [TestCase(ReadPath.InvalidHost, SourceAccountErrors.MisskeyUnavailable)]
    [TestCase(ReadPath.PrivateAddress, SourceAccountErrors.MisskeyUnavailable)]
    [TestCase(ReadPath.TimeLimit, SourceAccountErrors.MisskeyTimeLimit)]
    [TestCase(ReadPath.ChatForbidden, null)]
    public async Task No_log_line_last_error_or_answer_contains_a_marker(ReadPath path, string? expectedError)
    {
        var host = path switch
        {
            ReadPath.InvalidHost => UppercaseHost,
            ReadPath.PrivateAddress => PrivateHost,
            _ => HostMarker,
        };
        using var rig = new MisskeyPipelineRig();
        await rig.SeedAccountAsync(SourceProcessingMode.Distill, host: host, token: TokenMarker);
        var server = rig.Server.Host(host);
        server.Token = TokenMarker;
        server.Lists.Add(MisskeyTestJson.NotificationNode(
            NotificationIdMarker, "mention",
            MisskeyTestJson.NoteNode(
                NoteIdMarker, TextMarker, user: MisskeyTestJson.UserNode(username: AuthorMarker, name: AuthorMarker), created: Iso(Start.AddHours(-1))),
            Iso(Start.AddHours(-1))));
        server.Lists.AddChat(MisskeyTestJson.ChatMessageNode(
            ChatIdMarker, text: ChatTextMarker, fromUser: MisskeyTestJson.UserNode(username: AuthorMarker, name: AuthorMarker),
            created: Iso(Start.AddHours(-1))));
        if (path == ReadPath.TimeLimit)
        {
            rig.Llm.Configured = false;
            await rig.RunAsync();
            rig.Llm.Configured = true;
        }

        ScriptRead(rig, server, path);

        await rig.RunAsync();

        var account = await ReadAccountAsync();
        account.LastError.ShouldBe(expectedError);
        if (account.LastError is not null)
        {
            AllErrors.ShouldContain(account.LastError);
        }

        if (path != ReadPath.TimeLimit && account.LastError is not null)
        {
            rig.Logs.AllText.ShouldNotBeEmpty();
        }

        foreach (var line in rig.Logs.AllText)
        {
            foreach (var marker in ReadMarkers.Append(UppercaseHost))
            {
                line.ShouldNotContain(marker, Case.Insensitive);
            }
        }

        if (path is ReadPath.InvalidHost or ReadPath.PrivateAddress)
        {
            rig.Server.Requests.ShouldBeEmpty();
        }

        rig.Server.Violations.ShouldBeEmpty();
        if (path == ReadPath.Success)
        {
            await ShouldHoldNoTextAsync(rig);
        }
    }

    [TestCase(AuthPath.Success, HttpStatusCode.Created, StateCreated)]
    [TestCase(AuthPath.MetaNotFound, HttpStatusCode.FailedDependency, null)]
    [TestCase(AuthPath.MetaRateLimited, HttpStatusCode.TooManyRequests, null)]
    [TestCase(AuthPath.MetaServerError, HttpStatusCode.BadGateway, null)]
    [TestCase(AuthPath.MetaRedirect, HttpStatusCode.BadGateway, null)]
    [TestCase(AuthPath.MetaNotJson, HttpStatusCode.BadGateway, null)]
    [TestCase(AuthPath.MetaException, HttpStatusCode.BadGateway, null)]
    [TestCase(AuthPath.MetaNotMisskey, HttpStatusCode.FailedDependency, null)]
    [TestCase(AuthPath.PrivateAddress, HttpStatusCode.BadRequest, null)]
    [TestCase(AuthPath.CheckMalformed, HttpStatusCode.Created, "failed")]
    [TestCase(AuthPath.CheckServerError, HttpStatusCode.Created, "failed")]
    [TestCase(AuthPath.NotApproved, HttpStatusCode.Created, "expired")]
    [TestCase(AuthPath.ProbeForbidden, HttpStatusCode.Created, "missingPermission")]
    [TestCase(AuthPath.ProbeRefused, HttpStatusCode.Created, "failed")]
    [TestCase(AuthPath.ProbeRateLimited, HttpStatusCode.Created, "rateLimited")]
    public async Task No_log_line_or_answer_contains_a_marker_in_any_authorisation_path(
        AuthPath path, HttpStatusCode expectedStart, string? expectedState)
    {
        using var rig = await MisskeyApiRig.CreateAsync();
        var server = rig.Server.Host(HostMarker);
        server.Token = TokenMarker;
        server.UserName = UserMarker;
        ScriptAuthorisation(server, path);
        var answers = new List<(string Text, Func<string, bool> Allows)>();

        var start = await rig.StartAsync(new { server = path == AuthPath.PrivateAddress ? PrivateHost : HostMarker });
        var startText = await start.Content.ReadAsStringAsync();
        var started = start.StatusCode == HttpStatusCode.Created;
        string? session = null;
        if (started)
        {
            var authorizeUrl = JsonDocument.Parse(startText).RootElement.GetProperty("authorizeUrl").GetString()!;
            session = new Uri(authorizeUrl).AbsolutePath.Split('/').Last();
            QueryHelpers.ParseQuery(new Uri(authorizeUrl).Query).Keys.Order(StringComparer.Ordinal).ShouldBe(["name", "permission"]);
        }

        answers.Add((startText, marker => started && (marker == HostMarker || marker == session)));
        start.StatusCode.ShouldBe(expectedStart);
        if (expectedState is not null)
        {
            var attemptId = JsonDocument.Parse(startText).RootElement.GetProperty("authorisationId").GetGuid();
            var steps = Prepare(server, path);
            string? last = null;
            foreach (var seconds in steps)
            {
                rig.Advance(seconds);
                var poll = await rig.PollAsync(attemptId);
                poll.StatusCode.ShouldBe(HttpStatusCode.OK);
                var pollText = await poll.Content.ReadAsStringAsync();
                last = JsonDocument.Parse(pollText).RootElement.GetProperty("state").GetString();
                var isCreated = last == StateCreated;
                answers.Add((pollText, marker => isCreated && (marker == HostMarker || marker == UserMarker)));
            }

            last.ShouldBe(expectedState);
        }

        if (path == AuthPath.PrivateAddress)
        {
            rig.Server.Requests.ShouldBeEmpty();
        }

        if (path == AuthPath.Success)
        {
            answers[0].Text.ShouldContain(session!);
            answers[1].Text.ShouldContain(UserMarker);
        }

        var markers = new List<string> { HostMarker, TokenMarker, UserMarker, ServerNameMarker, MisskeyPipelineRig.OwnId, PrivateHost };
        if (session is not null)
        {
            markers.Add(session);
        }

        foreach (var line in rig.Logs.AllText)
        {
            foreach (var marker in markers)
            {
                line.ShouldNotContain(marker, Case.Insensitive);
            }
        }

        foreach (var (text, allows) in answers)
        {
            foreach (var marker in markers.Where(marker => !allows(marker)))
            {
                text.ShouldNotContain(marker, Case.Insensitive);
            }
        }

        rig.Server.Violations.ShouldBeEmpty();
    }

    private static IEnumerable<TestCaseData> RefusedBodies()
    {
        yield return new TestCaseData("{\"limit\":50,\"markAsRead\":true,\"includeTypes\":[\"mention\",\"reply\",\"quote\"]}");
        yield return new TestCaseData("{\"limit\":50,\"includeTypes\":[\"mention\",\"reply\",\"quote\"]}");
        yield return new TestCaseData($"{{\"limit\":50,\"markAsRead\":false,\"includeTypes\":[\"mention\",\"reply\",\"quote\"],\"i\":\"{TokenMarker}\"}}");
        yield return new TestCaseData($"{{\"limit\":50,\"markAsRead\":false,\"includeTypes\":[\"mention\",\"reaction\"],\"sinceId\":\"{NoteIdMarker}\"}}");
        yield return new TestCaseData($"{{\"limit\":50,\"markAsRead\":false,\"includeTypes\":[\"mention\",\"reply\",\"quote\"],\"extra\":\"{TextMarker}\"}}");
    }

    [TestCaseSource(nameof(RefusedBodies))]
    public async Task A_body_the_guard_refuses_is_never_sent_and_its_exception_holds_no_marker(string body)
    {
        using var server = new StrictMisskeyServer();
        server.Host(HostMarker).Token = TokenMarker;
        using var guard = new ReadOnlyRequestGuardHandler(MisskeyApiPaths.AllowList, MisskeyApiPaths.NoQueryKeys) { InnerHandler = server };
        using var http = new HttpClient(guard, disposeHandler: false);
        NetworkHttpClientSetup.ApplyDefaultHeaders(http, MisskeyApiConstants.ClientOptions);
        using var request = new HttpRequestMessage(HttpMethod.Post, $"https://{HostMarker}/{FakeMisskeyServer.ListPath}")
        {
            Content = new StringContent(body, Encoding.UTF8, MediaTypeNames.Application.Json),
        };
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(StrictMisskeyServer.BearerScheme, TokenMarker);

        var thrown = await Should.ThrowAsync<ReadOnlyRequestRefusedException>(() => http.SendAsync(request));

        foreach (var marker in new[] { TokenMarker, HostMarker, TextMarker, NoteIdMarker })
        {
            thrown.ToString().ShouldNotContain(marker, Case.Insensitive);
        }

        server.Requests.ShouldBeEmpty();
        server.Violations.ShouldBeEmpty();
    }

    private static void ScriptRead(MisskeyPipelineRig rig, FakeMisskeyHost server, ReadPath path)
    {
        var all = string.Join(' ', ReadMarkers);
        var body = "{\"error\":{\"message\":\"" + all + "\"}}";
        var handler = server.Handler;
        switch (path)
        {
            case ReadPath.TokenRefused:
                handler.Enqueue(FakeMisskeyServer.ListPath, new FakeHttpAnswer(HttpStatusCode.Unauthorized, body));
                break;
            case ReadPath.OtherForbidden:
                handler.Enqueue(FakeMisskeyServer.ListPath, new FakeHttpAnswer(HttpStatusCode.Forbidden, body));
                break;
            case ReadPath.RateLimited:
                handler.Enqueue(FakeMisskeyServer.ListPath, new FakeHttpAnswer(
                    HttpStatusCode.TooManyRequests, body, Headers: new Dictionary<string, string> { [RetryAfterHeader] = RetryAfterValue }));
                break;
            case ReadPath.ServerError:
                handler.Enqueue(FakeMisskeyServer.ListPath, new FakeHttpAnswer(HttpStatusCode.InternalServerError, body));
                break;
            case ReadPath.Redirect:
                handler.Enqueue(FakeMisskeyServer.ListPath, new FakeHttpAnswer(
                    HttpStatusCode.Redirect, body, Headers: new Dictionary<string, string> { ["Location"] = "https://" + HostMarker + "/" + all }));
                break;
            case ReadPath.NotJson:
                handler.Enqueue(FakeMisskeyServer.ListPath, new FakeHttpAnswer(HttpStatusCode.OK, all, MediaTypeNames.Text.Html));
                break;
            case ReadPath.Exception:
                handler.On(FakeMisskeyServer.ListPath, _ => throw new HttpRequestException(all));
                break;
            case ReadPath.ChatForbidden:
                handler.On(FakeMisskeyServer.ChatPath, _ => new FakeHttpAnswer(HttpStatusCode.Forbidden, body));
                break;
            case ReadPath.TimeLimit:
                handler.On(FakeMisskeyServer.NotePath, _ =>
                {
                    rig.Time.Advance(SlackDefaults.AccountReadTimeLimit + TimeSpan.FromSeconds(1));
                    return FakeHttpAnswer.Json(MisskeyTestJson.NoteNode(
                        NoteIdMarker, TextMarker, user: MisskeyTestJson.UserNode(username: AuthorMarker, name: AuthorMarker),
                        created: Iso(Start.AddHours(-1))).ToJsonString());
                });
                break;
        }
    }

    private static void ScriptAuthorisation(FakeMisskeyHost server, AuthPath path)
    {
        var all = string.Join(' ', ReadMarkers.Append(ServerNameMarker));
        var body = "{\"error\":{\"message\":\"" + all + "\"}}";
        var handler = server.Handler;
        handler.OnJson(FakeMisskeyHost.MetaPath, MisskeyTestJson.Meta(name: ServerNameMarker, uri: "https://" + HostMarker));
        switch (path)
        {
            case AuthPath.MetaNotFound:
                handler.On(FakeMisskeyHost.MetaPath, _ => new FakeHttpAnswer(HttpStatusCode.NotFound, body));
                break;
            case AuthPath.MetaRateLimited:
                handler.On(FakeMisskeyHost.MetaPath, _ => new FakeHttpAnswer(
                    HttpStatusCode.TooManyRequests, body, Headers: new Dictionary<string, string> { [RetryAfterHeader] = RetryAfterValue }));
                break;
            case AuthPath.MetaServerError:
                handler.On(FakeMisskeyHost.MetaPath, _ => new FakeHttpAnswer(HttpStatusCode.InternalServerError, body));
                break;
            case AuthPath.MetaRedirect:
                handler.On(FakeMisskeyHost.MetaPath, _ => new FakeHttpAnswer(
                    HttpStatusCode.Redirect, body, Headers: new Dictionary<string, string> { ["Location"] = "https://" + HostMarker + "/" + all }));
                break;
            case AuthPath.MetaNotJson:
                handler.On(FakeMisskeyHost.MetaPath, _ => new FakeHttpAnswer(HttpStatusCode.OK, all, MediaTypeNames.Text.Html));
                break;
            case AuthPath.MetaException:
                handler.On(FakeMisskeyHost.MetaPath, _ => throw new HttpRequestException(all));
                break;
            case AuthPath.MetaNotMisskey:
                handler.OnJson(FakeMisskeyHost.MetaPath, "{\"name\":\"" + ServerNameMarker + "\",\"notes\":\"" + all + "\"}");
                break;
        }
    }

    private static int[] Prepare(FakeMisskeyHost server, AuthPath path)
    {
        var all = string.Join(' ', ReadMarkers.Append(ServerNameMarker));
        var body = "{\"error\":{\"message\":\"" + all + "\"}}";
        switch (path)
        {
            case AuthPath.CheckMalformed:
                server.CheckScript = _ => FakeHttpAnswer.Json("{\"ok\":true,\"token\":\"" + all + "\",\"user\":{\"id\":\"" + all + "\"}}");
                return [IntervalSeconds, LifetimeSeconds - IntervalSeconds];
            case AuthPath.CheckServerError:
                server.CheckScript = _ => new FakeHttpAnswer(HttpStatusCode.InternalServerError, body);
                return [IntervalSeconds, LifetimeSeconds - IntervalSeconds];
            case AuthPath.NotApproved:
                return [IntervalSeconds, LifetimeSeconds - IntervalSeconds];
            case AuthPath.ProbeForbidden:
                server.Approved = true;
                server.Handler.On(FakeMisskeyServer.ListPath, _ => new FakeHttpAnswer(HttpStatusCode.Forbidden, body));
                return [IntervalSeconds];
            case AuthPath.ProbeRefused:
                server.Approved = true;
                server.Handler.On(FakeMisskeyServer.ListPath, _ => new FakeHttpAnswer(HttpStatusCode.Unauthorized, body));
                return [IntervalSeconds];
            case AuthPath.ProbeRateLimited:
                server.Approved = true;
                server.Handler.On(FakeMisskeyServer.ListPath, _ => new FakeHttpAnswer(
                    HttpStatusCode.TooManyRequests, body, Headers: new Dictionary<string, string> { [RetryAfterHeader] = RetryAfterValue }));
                return [IntervalSeconds];
            default:
                server.Approved = true;
                return [IntervalSeconds];
        }
    }

    private static async Task ShouldHoldNoTextAsync(MisskeyPipelineRig rig)
    {
        rig.Distiller.Messages.ShouldContain(message => message.BodyText.Contains(TextMarker, StringComparison.Ordinal));
        rig.Distiller.Messages.ShouldContain(message => message.BodyText.Contains(ChatTextMarker, StringComparison.Ordinal));
        await using var check = TestDatabase.CreateContext();
        foreach (var table in Tables)
        {
            var rows = await check.Database.SqlQueryRaw<string>($"SELECT row_to_json(t)::text AS \"Value\" FROM {table} t").ToListAsync();
            rows.ShouldNotBeEmpty();
            rows.ShouldAllBe(row => !row.Contains(TextMarker, StringComparison.Ordinal) && !row.Contains(ChatTextMarker, StringComparison.Ordinal)
                && !row.Contains(TokenMarker, StringComparison.Ordinal));
        }
    }
}
