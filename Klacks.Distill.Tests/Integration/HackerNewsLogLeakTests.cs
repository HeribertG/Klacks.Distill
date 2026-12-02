// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Mime;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using static Klacks.Distill.Tests.Integration.HackerNewsPipelineRig;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// A pass over a Hacker News account in every path (success, a user the API answers null for, 403, 500, a redirect, a redirect to a
/// private address, an answer that is not JSON, an exception whose message carries every marker, the time limit): no log line of any
/// component holds the user name, a title, a text, a sender or an id, and the account's error is one of the fixed constants. After a
/// success no column of the reference, note and cursor tables holds the text.
/// </summary>
[TestFixture]
public class HackerNewsLogLeakTests
{
    private const string OwnerMarker = "OwnerMarker7b8c";
    private const string SenderMarker = "SenderMarker5d2e";
    private const string TitleMarker = "title-marker-3f9a";
    private const string TextMarker = "text-marker-7b8c";
    private const long StoryId = 7771234567;
    private const int ReplyNumber = 881234567;

    private static readonly string[] Markers =
        [OwnerMarker, SenderMarker, TitleMarker, TextMarker, StoryId.ToString(), ReplyId(ReplyNumber).ToString()];

    private static readonly string[] Tables = ["message_ref", "message_note", "chat_cursor"];

    private static readonly string[] AllErrors =
    [
        SourceAccountErrors.HackerNewsUnavailable, SourceAccountErrors.HackerNewsTimeLimit, SourceAccountErrors.HackerNewsUserGone,
    ];

    public enum LeakPath
    {
        Success,
        NullUser,
        Forbidden,
        ServerError,
        Redirect,
        PrivateAddress,
        NotJson,
        Exception,
        TimeLimit,
    }

    [SetUp]
    public async Task SetUp() => await TestDatabase.ResetAsync();

    [TestCase(LeakPath.Success, null)]
    [TestCase(LeakPath.NullUser, SourceAccountErrors.HackerNewsUserGone)]
    [TestCase(LeakPath.Forbidden, SourceAccountErrors.HackerNewsUnavailable)]
    [TestCase(LeakPath.ServerError, SourceAccountErrors.HackerNewsUnavailable)]
    [TestCase(LeakPath.Redirect, SourceAccountErrors.HackerNewsUnavailable)]
    [TestCase(LeakPath.PrivateAddress, SourceAccountErrors.HackerNewsUnavailable)]
    [TestCase(LeakPath.NotJson, SourceAccountErrors.HackerNewsUnavailable)]
    [TestCase(LeakPath.Exception, SourceAccountErrors.HackerNewsUnavailable)]
    [TestCase(LeakPath.TimeLimit, SourceAccountErrors.HackerNewsTimeLimit)]
    public async Task No_log_line_or_last_error_contains_a_marker(LeakPath path, string? expectedError)
    {
        using var rig = new HackerNewsPipelineRig(OwnerMarker);
        await rig.SeedAccountAsync(SourceProcessingMode.Distill);
        rig.AddStory(StoryId, title: TitleMarker, kids: [ReplyId(ReplyNumber)]);
        rig.AddReply(ReplyNumber, parent: StoryId, by: SenderMarker, text: "<p>" + TextMarker + "</p>");
        Script(rig, path);

        await rig.RunAsync();

        var account = await ReadAccountAsync();
        account.LastError.ShouldBe(expectedError);
        account.NeedsSignIn.ShouldBeFalse();
        if (account.LastError is not null)
        {
            AllErrors.ShouldContain(account.LastError);
            rig.Logs.AllText.ShouldNotBeEmpty();
        }

        foreach (var line in rig.Logs.AllText)
        {
            foreach (var marker in Markers)
            {
                line.ShouldNotContain(marker, Case.Insensitive);
            }
        }

        if (path == LeakPath.Success)
        {
            await ShouldHoldNoTextAsync(rig);
        }
    }

    private static void Script(HackerNewsPipelineRig rig, LeakPath path)
    {
        var all = string.Join(' ', Markers);
        var body = "{\"error\":\"" + all + "\"}";
        var userPath = FakeHackerNewsHttpHandler.UserPath(OwnerMarker);
        var handler = rig.Server.Handler;
        switch (path)
        {
            case LeakPath.NullUser:
                rig.Server.RemoveUser();
                break;
            case LeakPath.Forbidden:
                handler.Answer(userPath, new FakeMastodonAnswer(HttpStatusCode.Forbidden, body));
                break;
            case LeakPath.ServerError:
                handler.Answer(userPath, new FakeMastodonAnswer(HttpStatusCode.InternalServerError, body));
                break;
            case LeakPath.Redirect:
                handler.Answer(userPath, new FakeMastodonAnswer(
                    HttpStatusCode.Redirect, body, Headers: new Dictionary<string, string> { ["Location"] = "https://evil.example/" + all }));
                break;
            case LeakPath.PrivateAddress:
                handler.Answer(userPath, new FakeMastodonAnswer(
                    HttpStatusCode.TemporaryRedirect, body, Headers: new Dictionary<string, string> { ["Location"] = "http://10.0.0.1/" + all }));
                break;
            case LeakPath.NotJson:
                handler.Answer(userPath, new FakeMastodonAnswer(HttpStatusCode.OK, all, MediaTypeNames.Text.Html));
                break;
            case LeakPath.Exception:
                handler.Fail(userPath, new HttpRequestException(all));
                break;
            case LeakPath.TimeLimit:
                rig.Server.DuringRequest = _ => rig.Time.Advance(SlackDefaults.AccountReadTimeLimit + TimeSpan.FromSeconds(1));
                break;
        }
    }

    private static async Task ShouldHoldNoTextAsync(HackerNewsPipelineRig rig)
    {
        rig.Distiller.Messages.ShouldContain(message => message.BodyText.Contains(TextMarker, StringComparison.Ordinal));
        await using var check = TestDatabase.CreateContext();
        foreach (var table in Tables)
        {
            var rows = await check.Database.SqlQueryRaw<string>($"SELECT row_to_json(t)::text AS \"Value\" FROM {table} t").ToListAsync();
            rows.ShouldNotBeEmpty();
            rows.ShouldAllBe(row => !row.Contains(TextMarker, StringComparison.Ordinal));
        }
    }
}
