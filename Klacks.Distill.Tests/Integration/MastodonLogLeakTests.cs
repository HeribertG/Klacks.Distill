// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Mime;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using static Klacks.Distill.Tests.Integration.MastodonPipelineRig;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// A pass over a Mastodon account in every path (success, 401, 403, 429, 500, redirect, an answer that is not JSON, an exception whose
/// message carries every marker, a stored host that is not in its normalised form): no log line of any component holds the token, the
/// instance host, an id, a name, an address or the text, and the account's error is one of the fixed constants. After a success no
/// column of the reference, note and cursor tables holds the text or the token.
/// </summary>
[TestFixture]
public class MastodonLogLeakTests
{
    private const string HostMarker = "marker-host-7f3a.example";
    private const string UppercaseHost = "Marker-Host-7f3a.example";
    private const string TextMarker = "text-marker-7b8c";
    private const string NameMarker = "NameMarker7b8c";
    private const string AcctMarker = "acctmarker5d2e";
    private const string NotificationId = "7771234567";
    private const string StatusId = "8881234567";
    private const string SenderId = "9991234567";

    private static readonly string[] Markers = [Token, HostMarker, TextMarker, NameMarker, AcctMarker, NotificationId, StatusId, SenderId];

    private static readonly string[] Tables = ["message_ref", "message_note", "chat_cursor"];

    private static readonly string[] AllErrors =
    [
        SourceAccountErrors.SignInRequired, SourceAccountErrors.MastodonRateLimited, SourceAccountErrors.MastodonUnavailable,
        SourceAccountErrors.MastodonTimeLimit,
    ];

    public enum LeakPath
    {
        Success,
        Unauthorized,
        Forbidden,
        RateLimited,
        ServerError,
        Redirect,
        NotJson,
        Exception,
        InvalidHost,
    }

    [SetUp]
    public async Task SetUp() => await TestDatabase.ResetAsync();

    [TestCase(LeakPath.Success, null)]
    [TestCase(LeakPath.Unauthorized, SourceAccountErrors.SignInRequired)]
    [TestCase(LeakPath.Forbidden, SourceAccountErrors.MastodonUnavailable)]
    [TestCase(LeakPath.RateLimited, SourceAccountErrors.MastodonRateLimited)]
    [TestCase(LeakPath.ServerError, SourceAccountErrors.MastodonUnavailable)]
    [TestCase(LeakPath.Redirect, SourceAccountErrors.MastodonUnavailable)]
    [TestCase(LeakPath.NotJson, SourceAccountErrors.MastodonUnavailable)]
    [TestCase(LeakPath.Exception, SourceAccountErrors.MastodonUnavailable)]
    [TestCase(LeakPath.InvalidHost, SourceAccountErrors.MastodonUnavailable)]
    public async Task No_log_line_and_no_last_error_contains_a_marker_in_any_path(LeakPath path, string? expectedError)
    {
        using var rig = new MastodonPipelineRig(path == LeakPath.InvalidHost ? UppercaseHost : HostMarker);
        await rig.SeedAccountAsync(SourceProcessingMode.Distill);
        rig.Server.Add(MastodonTestJson.NotificationNode(
            NotificationId, statusId: StatusId, accountId: SenderId, acct: AcctMarker + "@remote.example", displayName: NameMarker,
            content: "<p>" + TextMarker + "</p>", created: Iso(Start.AddHours(-1))));
        Script(rig, path);

        await rig.RunAsync();

        var account = await ReadAccountAsync();
        account.LastError.ShouldBe(expectedError);
        if (account.LastError is not null)
        {
            AllErrors.ShouldContain(account.LastError);
            rig.Logs.AllText.ShouldNotBeEmpty();
        }

        foreach (var line in rig.Logs.AllText)
        {
            foreach (var marker in Markers.Append(UppercaseHost))
            {
                line.ShouldNotContain(marker, Case.Insensitive);
            }
        }

        if (path == LeakPath.InvalidHost)
        {
            rig.Server.Handler.Requests.ShouldBeEmpty();
        }

        if (path == LeakPath.Success)
        {
            await ShouldHoldNoTextAsync(rig);
        }
    }

    private static void Script(MastodonPipelineRig rig, LeakPath path)
    {
        var all = string.Join(' ', Markers);
        var body = "{\"error\":\"" + all + "\"}";
        var handler = rig.Server.Handler;
        switch (path)
        {
            case LeakPath.Unauthorized:
                handler.Enqueue(FakeMastodonServer.ListPath, new FakeMastodonAnswer(HttpStatusCode.Unauthorized, body));
                break;
            case LeakPath.Forbidden:
                handler.Enqueue(FakeMastodonServer.ListPath, new FakeMastodonAnswer(HttpStatusCode.Forbidden, body));
                break;
            case LeakPath.RateLimited:
                handler.Enqueue(FakeMastodonServer.ListPath, new FakeMastodonAnswer(
                    HttpStatusCode.TooManyRequests, body, Headers: new Dictionary<string, string> { ["Retry-After"] = "30" }));
                break;
            case LeakPath.ServerError:
                handler.Enqueue(FakeMastodonServer.ListPath, new FakeMastodonAnswer(HttpStatusCode.InternalServerError, body));
                break;
            case LeakPath.Redirect:
                handler.Enqueue(FakeMastodonServer.ListPath, new FakeMastodonAnswer(
                    HttpStatusCode.Redirect, body, Headers: new Dictionary<string, string> { ["Location"] = "https://" + HostMarker + "/" + all }));
                break;
            case LeakPath.NotJson:
                handler.Enqueue(FakeMastodonServer.ListPath, new FakeMastodonAnswer(HttpStatusCode.OK, all, MediaTypeNames.Text.Html));
                break;
            case LeakPath.Exception:
                handler.On(FakeMastodonServer.ListPath, _ => throw new HttpRequestException(all));
                break;
        }
    }

    private static async Task ShouldHoldNoTextAsync(MastodonPipelineRig rig)
    {
        rig.Distiller.Messages.ShouldContain(message => message.BodyText.Contains(TextMarker, StringComparison.Ordinal));
        await using var check = TestDatabase.CreateContext();
        foreach (var table in Tables)
        {
            var rows = await check.Database.SqlQueryRaw<string>($"SELECT row_to_json(t)::text AS \"Value\" FROM {table} t").ToListAsync();
            rows.ShouldNotBeEmpty();
            rows.ShouldAllBe(row => !row.Contains(TextMarker, StringComparison.Ordinal) && !row.Contains(Token, StringComparison.Ordinal));
        }
    }
}
