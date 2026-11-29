// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.Json;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// <c>GET /api/notes</c> and its counts over the real application: with the purge switch off every note is listed and counted as
/// before; with it on (the default), a note whose 90 days are over is not listed, the total and the open count follow, its open link
/// is not found before the purge deleted it, and the open link of a note the purge deleted (reference removed, mail reference bared,
/// or a chat note deleted alone) is not found in both switch states, so that answer comes from the deletion itself.
/// </summary>
[TestFixture]
public class NotePurgeListApiTests
{
    private const string NotesPath = "/api/notes";
    private const string CountsPath = "/api/notes/counts";
    private const int ExpiredAgeDays = 100;
    private const int YoungAgeDays = 10;
    private const string WebmailHost = "imap.gmx.net";
    private const string WebmailUser = "me@gmx.net";
    private const string WebmailStartPage = "https://www.gmx.net/mail/";

    private static readonly Guid Account = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid SlackAccount = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private Guid _expired;
    private Guid _young;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await PurgeSeed.AddMailAccountAsync(Account, 7, 1000);
        _expired = await PurgeSeed.AddNoteAsync(Account, "7:1", DateTime.UtcNow.AddDays(-ExpiredAgeDays));
        _young = await PurgeSeed.AddNoteAsync(Account, "7:2", DateTime.UtcNow.AddDays(-YoungAgeDays));
    }

    [Test]
    public async Task While_the_purge_is_off_the_list_shows_every_note()
    {
        await using var factory = new DistillApiFactory(services => services.Configure<DistillOptions>(options => options.NotePurgeEnabled = false));

        (await ListedTotalAsync(factory)).ShouldBe(2);
    }

    [Test]
    public async Task While_the_purge_is_on_the_list_hides_the_note_whose_days_are_over()
    {
        await using var factory = new DistillApiFactory();

        (await ListedTotalAsync(factory)).ShouldBe(1);
    }

    [TestCase(false, 2)]
    [TestCase(true, 1)]
    public async Task The_open_count_follows_the_list(bool enabled, int open)
    {
        await using var factory = new DistillApiFactory(services => services.Configure<DistillOptions>(options => options.NotePurgeEnabled = enabled));
        using var client = await factory.CreateSignedInClientAsync();

        var counts = JsonDocument.Parse(await client.GetStringAsync(CountsPath)).RootElement;

        counts.GetProperty("open").GetInt32().ShouldBe(open);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task The_open_link_of_a_note_whose_days_are_over_is_not_found_only_while_the_purge_is_on(bool enabled)
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await context.SourceAccounts.Where(account => account.Id == Account).ExecuteUpdateAsync(setters => setters
                .SetProperty(account => account.Host, WebmailHost)
                .SetProperty(account => account.UserName, WebmailUser));
        }

        await using var factory = new DistillApiFactory(services => services.Configure<DistillOptions>(options => options.NotePurgeEnabled = enabled));
        using var client = await factory.CreateSignedInClientAsync();

        var young = await client.PostAsync($"{NotesPath}/{_young}/open-link", content: null);
        var expired = await client.PostAsync($"{NotesPath}/{_expired}/open-link", content: null);

        young.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonDocument.Parse(await young.Content.ReadAsStringAsync()).RootElement.GetProperty("url").GetString().ShouldBe(WebmailStartPage);
        if (enabled)
        {
            expired.StatusCode.ShouldBe(HttpStatusCode.NotFound);
            var root = JsonDocument.Parse(await expired.Content.ReadAsStringAsync()).RootElement;
            root.TryGetProperty("detail", out _).ShouldBeFalse();
            root.TryGetProperty("kind", out _).ShouldBeFalse();
        }
        else
        {
            expired.StatusCode.ShouldBe(HttpStatusCode.OK);
            JsonDocument.Parse(await expired.Content.ReadAsStringAsync()).RootElement.GetProperty("url").GetString().ShouldBe(WebmailStartPage);
        }
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task The_open_link_of_a_purged_note_is_not_found(bool enabled)
    {
        await using var factory = Factory(enabled);
        using var client = await factory.CreateSignedInClientAsync();
        await using (var context = TestDatabase.CreateContext())
        {
            await new MessagePurgeRepository(context).ApplyAsync([_expired], [], [], CancellationToken.None);
        }

        var response = await client.PostAsync($"{NotesPath}/{_expired}/open-link", content: null);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task The_open_link_of_a_bare_mail_reference_is_not_found(bool enabled)
    {
        await using var factory = Factory(enabled);
        using var client = await factory.CreateSignedInClientAsync();
        await using (var context = TestDatabase.CreateContext())
        {
            await new MessagePurgeRepository(context).ApplyAsync([], [_expired], [], CancellationToken.None);
        }

        var response = await client.PostAsync($"{NotesPath}/{_expired}/open-link", content: null);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task The_open_link_of_a_chat_reference_whose_note_alone_was_deleted_is_not_found(bool enabled)
    {
        await PurgeSeed.AddSlackAccountAsync(SlackAccount);
        var chat = await PurgeSeed.AddNoteAsync(
            SlackAccount, PurgeSeed.ChatId, DateTime.UtcNow.AddDays(-ExpiredAgeDays), ChatContext.DirectMessage, MessagePlatform.Slack);
        await using var factory = Factory(enabled);
        using var client = await factory.CreateSignedInClientAsync();
        await using (var context = TestDatabase.CreateContext())
        {
            await new MessagePurgeRepository(context).ApplyAsync([], [], [chat], CancellationToken.None);
        }

        var response = await client.PostAsync($"{NotesPath}/{chat}/open-link", content: null);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private static DistillApiFactory Factory(bool purgeEnabled) =>
        new(services => services.Configure<DistillOptions>(options => options.NotePurgeEnabled = purgeEnabled));

    private static async Task<int> ListedTotalAsync(DistillApiFactory factory)
    {
        using var client = await factory.CreateSignedInClientAsync();
        var page = JsonDocument.Parse(await client.GetStringAsync(NotesPath)).RootElement;
        return page.GetProperty("totalCount").GetInt32();
    }
}
