// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Mime;
using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using static Klacks.Distill.Tests.Integration.DiscoursePipelineRig;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// A pass over a Discourse account and a device authorisation in every path (success, refused key, other 403, 429, 500, redirect,
/// an answer that is not JSON, an address that is private, an exception whose message carries every marker, a stored host that is
/// not in its normalised form, the time limit, a payload that cannot be used, a denial): no log line of any component and no answer
/// of the application holds the forum host, a user name, the key, the nonce, a device code, a user code, a title, a text or an id,
/// and the account's error is one of the fixed constants. After a success no column of the reference, note and cursor tables holds
/// the text or the key.
/// </summary>
[TestFixture]
public class DiscourseLogLeakTests
{
    private const string HostMarker = "marker-host-7f3a.example";
    private const string UppercaseHost = "Marker-Host-7f3a.example";
    private const string TextMarker = "text-marker-7b8c";
    private const string AuthorMarker = "AuthorMarker7b8c";
    private const string TitleMarker = "TitleMarker7b8c";
    private const string NotificationId = "7771234567";
    private const string PostIdMarker = "8881234567";
    private const string PrivateHost = "192.168.1.10";
    private const string CreatedState = "created";
    private const string AuthorisedStatus = "authorized";
    private const string DeniedStatus = "access_denied";
    private const string UnusablePayload = "not json at all";
    private const string RetryAfterHeader = "Retry-After";
    private const string RetryAfterValue = "30";
    private const int IntervalSeconds = 5;
    private const int LifetimeSeconds = 600;

    private static readonly string[] ReadMarkers =
        [Key, HostMarker, TextMarker, AuthorMarker, TitleMarker, NotificationId, PostIdMarker];

    private static readonly string[] Tables = ["message_ref", "message_note", "chat_cursor"];

    private static readonly string[] AllErrors =
    [
        SourceAccountErrors.SignInRequired, SourceAccountErrors.DiscourseRateLimited, SourceAccountErrors.DiscourseUnavailable,
        SourceAccountErrors.DiscourseTimeLimit,
    ];

    public enum ReadPath
    {
        Success,
        KeyRefused,
        OtherForbidden,
        RateLimited,
        ServerError,
        Redirect,
        NotJson,
        Exception,
        InvalidHost,
        TimeLimit,
    }

    public enum AuthPath
    {
        Success,
        ScopeForbidden,
        RateLimited,
        ServerError,
        Redirect,
        NotJson,
        PrivateAddress,
        Exception,
        BadPayload,
        Denied,
        Expired,
    }

    [SetUp]
    public async Task SetUp() => await TestDatabase.ResetAsync();

    [TestCase(ReadPath.Success, null)]
    [TestCase(ReadPath.KeyRefused, SourceAccountErrors.SignInRequired)]
    [TestCase(ReadPath.OtherForbidden, SourceAccountErrors.DiscourseUnavailable)]
    [TestCase(ReadPath.RateLimited, SourceAccountErrors.DiscourseRateLimited)]
    [TestCase(ReadPath.ServerError, SourceAccountErrors.DiscourseUnavailable)]
    [TestCase(ReadPath.Redirect, SourceAccountErrors.DiscourseUnavailable)]
    [TestCase(ReadPath.NotJson, SourceAccountErrors.DiscourseUnavailable)]
    [TestCase(ReadPath.Exception, SourceAccountErrors.DiscourseUnavailable)]
    [TestCase(ReadPath.InvalidHost, SourceAccountErrors.DiscourseUnavailable)]
    [TestCase(ReadPath.TimeLimit, SourceAccountErrors.DiscourseTimeLimit)]
    public async Task No_log_line_or_last_error_contains_a_marker_in_any_read_path(ReadPath path, string? expectedError)
    {
        var host = path == ReadPath.InvalidHost ? UppercaseHost : HostMarker;
        using var rig = new DiscoursePipelineRig();
        await rig.SeedAccountAsync(SourceProcessingMode.Distill, host: host);
        var forum = rig.Server.Forum(host);
        forum.Add(DiscourseTestJson.NotificationNode(
            long.Parse(NotificationId), DiscourseNotificationTypes.Mentioned, long.Parse(PostIdMarker), AuthorMarker, TitleMarker,
            Iso(Start.AddHours(-1)), AuthorMarker));
        forum.AddPost(long.Parse(PostIdMarker), AuthorMarker, TextMarker);
        if (path == ReadPath.TimeLimit)
        {
            rig.Llm.Configured = false;
            await rig.RunAsync();
            rig.Llm.Configured = true;
        }

        ScriptRead(rig, forum, path);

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

        if (path == ReadPath.InvalidHost)
        {
            rig.Server.Requests.ShouldBeEmpty();
        }

        rig.Server.Violations.ShouldBeEmpty();
        if (path == ReadPath.Success)
        {
            await ShouldHoldNoTextAsync(rig);
        }
    }

    [TestCase(AuthPath.Success, HttpStatusCode.Created, "created")]
    [TestCase(AuthPath.ScopeForbidden, HttpStatusCode.FailedDependency, null)]
    [TestCase(AuthPath.RateLimited, HttpStatusCode.TooManyRequests, null)]
    [TestCase(AuthPath.ServerError, HttpStatusCode.BadGateway, null)]
    [TestCase(AuthPath.Redirect, HttpStatusCode.BadGateway, null)]
    [TestCase(AuthPath.NotJson, HttpStatusCode.BadGateway, null)]
    [TestCase(AuthPath.PrivateAddress, HttpStatusCode.BadRequest, null)]
    [TestCase(AuthPath.Exception, HttpStatusCode.BadGateway, null)]
    [TestCase(AuthPath.BadPayload, HttpStatusCode.Created, "failed")]
    [TestCase(AuthPath.Denied, HttpStatusCode.Created, "denied")]
    [TestCase(AuthPath.Expired, HttpStatusCode.Created, "expired")]
    public async Task No_log_line_or_answer_contains_a_marker_in_any_authorisation_path(
        AuthPath path, HttpStatusCode expectedStart, string? expectedState)
    {
        using var rig = await DiscourseApiRig.CreateAsync();
        ScriptAuthorisation(rig, path);
        var answers = new List<(string Text, Func<string, bool> Allows)>();

        var start = await rig.StartAsync(new { forum = path == AuthPath.PrivateAddress ? PrivateHost : FakeDiscourseServer.DefaultHost });
        var startText = await start.Content.ReadAsStringAsync();
        var started = start.StatusCode == HttpStatusCode.Created;
        answers.Add((startText, marker => started && AllowedInAStartAnswer(marker)));

        start.StatusCode.ShouldBe(expectedStart);
        if (expectedState is not null)
        {
            var attemptId = JsonDocument.Parse(startText).RootElement.GetProperty("authorisationId").GetGuid();
            Prepare(rig, path);
            var poll = await rig.PollAsync(attemptId);
            var pollText = await poll.Content.ReadAsStringAsync();
            answers.Add((pollText, marker => expectedState == CreatedState && marker == FakeDiscourseAuthorisationHandler.Host));
            JsonDocument.Parse(pollText).RootElement.GetProperty("state").GetString().ShouldBe(expectedState);
        }

        if (path == AuthPath.PrivateAddress)
        {
            rig.Server.Requests.ShouldBeEmpty();
        }

        var markers = AuthorisationMarkers(rig);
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

    private static bool AllowedInAStartAnswer(string marker) =>
        marker is FakeDiscourseAuthorisationHandler.Host or FakeDiscourseAuthorisationHandler.UserCode or FakeDiscourseAuthorisationHandler.RequestToken;

    private static string[] AuthorisationMarkers(DiscourseApiRig rig)
    {
        var markers = new List<string>
        {
            FakeDiscourseAuthorisationHandler.Host, FakeDiscourseAuthorisationHandler.UserCode, FakeDiscourseAuthorisationHandler.DeviceCode,
            FakeDiscourseAuthorisationHandler.RequestToken, FakeDiscourseAuthorisationHandler.Key, TitleMarker, PrivateHost,
        };
        if (rig.Server.Authorisation.PostedNonce is { } nonce)
        {
            markers.Add(nonce);
        }

        return [.. markers];
    }

    private static void Prepare(DiscourseApiRig rig, AuthPath path)
    {
        var forum = rig.Server.Authorisation;
        switch (path)
        {
            case AuthPath.Success:
                forum.PollStatus = AuthorisedStatus;
                rig.Advance(IntervalSeconds);
                break;
            case AuthPath.BadPayload:
                forum.PollStatus = AuthorisedStatus;
                forum.PayloadJson = UnusablePayload;
                rig.Advance(IntervalSeconds);
                break;
            case AuthPath.Denied:
                forum.PollStatus = DeniedStatus;
                rig.Advance(IntervalSeconds);
                break;
            case AuthPath.Expired:
                rig.Advance(LifetimeSeconds);
                break;
        }
    }

    private static void ScriptAuthorisation(DiscourseApiRig rig, AuthPath path)
    {
        var forum = rig.Server.Authorisation;
        forum.InfoJson = "{\"title\":\"" + TitleMarker + "\",\"description\":\"d\",\"login_required\":false}";
        var all = string.Join(' ', AuthorisationMarkers(rig));
        var body = "{\"error\":\"" + all + "\"}";
        switch (path)
        {
            case AuthPath.ScopeForbidden:
                forum.DeviceAnswer = new FakeHttpAnswer(HttpStatusCode.Forbidden, body);
                break;
            case AuthPath.RateLimited:
                forum.Http.On(FakeDiscourseAuthorisationHandler.InfoPath, _ => new FakeHttpAnswer(
                    HttpStatusCode.TooManyRequests, body, Headers: new Dictionary<string, string> { [RetryAfterHeader] = RetryAfterValue }));
                break;
            case AuthPath.ServerError:
                forum.Http.On(FakeDiscourseAuthorisationHandler.InfoPath, _ => new FakeHttpAnswer(HttpStatusCode.InternalServerError, body));
                break;
            case AuthPath.Redirect:
                forum.Http.On(FakeDiscourseAuthorisationHandler.InfoPath, _ => new FakeHttpAnswer(
                    HttpStatusCode.Redirect, body, Headers: new Dictionary<string, string> { ["Location"] = "https://" + HostMarker + "/" + all }));
                break;
            case AuthPath.NotJson:
                forum.Http.On(FakeDiscourseAuthorisationHandler.InfoPath, _ => new FakeHttpAnswer(HttpStatusCode.OK, all, MediaTypeNames.Text.Html));
                break;
            case AuthPath.Exception:
                forum.Http.On(FakeDiscourseAuthorisationHandler.DevicePath, _ => throw new HttpRequestException(all));
                break;
        }
    }

    private static void ScriptRead(DiscoursePipelineRig rig, FakeDiscourseForum forum, ReadPath path)
    {
        var all = string.Join(' ', ReadMarkers);
        var body = "{\"errors\":[\"" + all + "\"],\"error_type\":\"";
        var handler = forum.Handler;
        switch (path)
        {
            case ReadPath.KeyRefused:
                handler.Enqueue(FakeDiscourseForum.ListPath, new FakeHttpAnswer(HttpStatusCode.Forbidden, body + "invalid_access\"}"));
                break;
            case ReadPath.OtherForbidden:
                handler.Enqueue(FakeDiscourseForum.ListPath, new FakeHttpAnswer(HttpStatusCode.Forbidden, body + "not_found\"}"));
                break;
            case ReadPath.RateLimited:
                handler.Enqueue(FakeDiscourseForum.ListPath, new FakeHttpAnswer(
                    HttpStatusCode.TooManyRequests, body + "rate_limit\"}",
                    Headers: new Dictionary<string, string> { [RetryAfterHeader] = RetryAfterValue }));
                break;
            case ReadPath.ServerError:
                handler.Enqueue(FakeDiscourseForum.ListPath, new FakeHttpAnswer(HttpStatusCode.InternalServerError, body + "x\"}"));
                break;
            case ReadPath.Redirect:
                handler.Enqueue(FakeDiscourseForum.ListPath, new FakeHttpAnswer(
                    HttpStatusCode.Redirect, body + "x\"}", Headers: new Dictionary<string, string> { ["Location"] = "https://" + HostMarker + "/" + all }));
                break;
            case ReadPath.NotJson:
                handler.Enqueue(FakeDiscourseForum.ListPath, new FakeHttpAnswer(HttpStatusCode.OK, all, MediaTypeNames.Text.Html));
                break;
            case ReadPath.Exception:
                handler.On(FakeDiscourseForum.ListPath, _ => throw new HttpRequestException(all));
                break;
            case ReadPath.TimeLimit:
                handler.On(FakeDiscourseForum.PostPath(long.Parse(PostIdMarker)), _ =>
                {
                    rig.Time.Advance(SlackDefaults.AccountReadTimeLimit + TimeSpan.FromSeconds(1));
                    return FakeHttpAnswer.Json(DiscourseTestJson.Post(long.Parse(PostIdMarker), AuthorMarker, TextMarker));
                });
                break;
        }
    }

    private static async Task ShouldHoldNoTextAsync(DiscoursePipelineRig rig)
    {
        rig.Distiller.Messages.ShouldContain(message => message.BodyText.Contains(TextMarker, StringComparison.Ordinal));
        await using var check = TestDatabase.CreateContext();
        foreach (var table in Tables)
        {
            var rows = await check.Database.SqlQueryRaw<string>($"SELECT row_to_json(t)::text AS \"Value\" FROM {table} t").ToListAsync();
            rows.ShouldNotBeEmpty();
            rows.ShouldAllBe(row => !row.Contains(TextMarker, StringComparison.Ordinal) && !row.Contains(Key, StringComparison.Ordinal));
        }
    }
}
