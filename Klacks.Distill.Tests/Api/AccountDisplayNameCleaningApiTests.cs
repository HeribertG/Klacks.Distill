// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The four routes that set an account's display name (password mailbox create, Microsoft sign-in start, Slack create, rename) clean
/// it with the same rule and refuse with 400 a name that is empty after cleaning, without storing or starting anything.
/// </summary>
[TestFixture]
public class AccountDisplayNameCleaningApiTests
{
    private const string AccountsPath = "/api/source-accounts";
    private const string MicrosoftSignInsPath = "/api/microsoft-sign-ins";
    private const string SlackAccountsPath = "/api/slack-accounts";
    private const string Token = "xoxp-1111-2222-token-marker-5f6a";
    private const int RightToLeftOverride = 0x202E;
    private const int LeftToRightIsolate = 0x2066;
    private const int ZeroWidthSpace = 0x200B;

    private FakeSlackTokenVerifier _verifier = null!;
    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _verifier = new FakeSlackTokenVerifier();
        _factory = new DistillApiFactory(services => services.AddSingleton<ISlackTokenVerifier>(_verifier));
        _client = await _factory.CreateSignedInClientAsync();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _verifier.Result = SlackTokenCheck.Valid(FakeSlackTokenVerifier.DefaultIdentity);
        _verifier.ResultFor = null;
    }

    [Test]
    public async Task A_name_that_is_only_format_characters_is_refused_on_all_four_routes_and_nothing_is_stored()
    {
        var invisible = Text(RightToLeftOverride) + Text(ZeroWidthSpace) + Text(LeftToRightIsolate);
        var renamed = await SeedAsync();

        var imap = await _client.PostAsJsonAsync(AccountsPath, ImapBody(invisible));
        var microsoft = await _client.PostAsJsonAsync(MicrosoftSignInsPath, new { displayName = invisible, mailboxAddress = "someone@outlook.com" });
        var slack = await _client.PostAsJsonAsync(SlackAccountsPath, new { displayName = invisible, userToken = Token });
        var rename = await _client.PutAsJsonAsync($"{AccountsPath}/{renamed}/display-name", new { displayName = invisible });

        imap.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        microsoft.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        slack.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        rename.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.SingleAsync()).DisplayName.ShouldBe("Original");
    }

    [Test]
    public async Task A_new_password_mailbox_stores_its_name_cleaned()
    {
        var response = await _client.PostAsJsonAsync(AccountsPath, ImapBody("  Work\r\n" + Text(RightToLeftOverride) + "Mail  "));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var listed = JsonDocument.Parse(await _client.GetStringAsync(AccountsPath)).RootElement.EnumerateArray().Single();
        listed.GetProperty("displayName").GetString().ShouldBe("Work Mail");
    }

    [Test]
    public async Task A_rename_with_a_bidi_override_stores_the_name_without_it()
    {
        var id = await SeedAsync();

        var response = await _client.PutAsJsonAsync(
            $"{AccountsPath}/{id}/display-name", new { displayName = "Anna" + Text(RightToLeftOverride) + " Work" + Text(LeftToRightIsolate) });

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.SingleAsync()).DisplayName.ShouldBe("Anna Work");
    }

    private static object ImapBody(string displayName) => new
    {
        displayName, host = "imap.example.org", port = 993, useSsl = true, userName = "me@example.org", password = "mailbox-password",
    };

    private static string Text(int codePoint) => char.ConvertFromUtf32(codePoint);

    private static async Task<Guid> SeedAsync()
    {
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Imap, AuthKind = SourceAuthKind.Password, DisplayName = "Original", Host = "h",
            UserName = "u", ProtectedSecret = "secret", IsEnabled = true, CreatedUtc = DateTime.UtcNow,
        };
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(account);
        await context.SaveChangesAsync();
        return account.Id;
    }
}
