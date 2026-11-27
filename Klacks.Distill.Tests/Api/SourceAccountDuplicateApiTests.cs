// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

[TestFixture]
public class SourceAccountDuplicateApiTests
{
    private const string AccountsPath = "/api/source-accounts";
    private const string Host = "imap.duplicate-check.example";
    private const string UserName = "marker-user-6b2d@duplicate-check.example";
    private const string Password = "mailbox-secret-8e1f4a";
    private const int SimultaneousCreates = 8;
    private const int Rounds = 4;

    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _factory = new DistillApiFactory();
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
        _factory.Logs.Clear();
    }

    [Test]
    public async Task A_second_password_mailbox_for_the_same_host_and_user_is_refused_with_422_and_an_empty_detail()
    {
        (await CreateAsync(Host, UserName)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var second = await CreateAsync(Host, UserName);

        second.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        var body = await second.Content.ReadAsStringAsync();
        body.ShouldNotContain(Host);
        body.ShouldNotContain(UserName);
        body.ShouldNotContain(Password);
        (await AccountCountAsync()).ShouldBe(1);
        _factory.Logs.AllText.ShouldNotContain(text => text.Contains(UserName, StringComparison.Ordinal));
        _factory.Logs.AllText.ShouldNotContain(text => text.Contains(Password, StringComparison.Ordinal));
    }

    [TestCase("IMAP.DUPLICATE-CHECK.EXAMPLE", "MARKER-USER-6B2D@DUPLICATE-CHECK.EXAMPLE")]
    [TestCase("  imap.duplicate-check.example  ", "  marker-user-6b2d@duplicate-check.example  ")]
    public async Task The_comparison_ignores_letter_case_and_surrounding_spaces(string host, string userName)
    {
        (await CreateAsync(Host, UserName)).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await CreateAsync(host, userName)).StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        (await AccountCountAsync()).ShouldBe(1);
    }

    [Test]
    public async Task Another_user_on_the_same_host_is_accepted()
    {
        (await CreateAsync(Host, UserName)).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await CreateAsync(Host, "someone-else@duplicate-check.example")).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await AccountCountAsync()).ShouldBe(2);
    }

    [Test]
    public async Task A_microsoft_account_on_the_same_mailbox_counts_as_a_duplicate()
    {
        await SeedMicrosoftAccountAsync();

        var response = await CreateAsync(MicrosoftMailboxDefaults.ImapHost, UserName);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await AccountCountAsync()).ShouldBe(1);
    }

    [Test]
    public async Task Invalid_input_is_refused_with_400_even_when_it_would_also_be_a_duplicate()
    {
        (await CreateAsync(Host, UserName)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var invalid = await _client.PostAsJsonAsync(AccountsPath, NewBody(Host, UserName, port: 0));

        invalid.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task Of_several_simultaneous_creates_of_the_same_mailbox_exactly_one_is_stored()
    {
        for (var round = 0; round < Rounds; round++)
        {
            var userName = $"round-{round}-{UserName}";

            var answers = await Task.WhenAll(
                Enumerable.Range(0, SimultaneousCreates).Select(_ => Task.Run(() => CreateAsync(Host, userName))));

            var created = answers.Count(answer => answer.StatusCode == HttpStatusCode.OK);
            var refused = answers.Count(answer => answer.StatusCode == HttpStatusCode.UnprocessableEntity);
            (created, refused).ShouldBe((1, SimultaneousCreates - 1), $"round {round}: created and refused answers");
        }

        (await AccountCountAsync()).ShouldBe(Rounds);
    }

    private Task<HttpResponseMessage> CreateAsync(string host, string userName) =>
        _client.PostAsJsonAsync(AccountsPath, NewBody(host, userName, port: 993));

    private static object NewBody(string host, string userName, int port) => new
    {
        displayName = "Private", host, port, useSsl = true, userName, password = Password,
    };

    private async Task<int> AccountCountAsync() =>
        JsonDocument.Parse(await _client.GetStringAsync(AccountsPath)).RootElement.GetArrayLength();

    private async Task SeedMicrosoftAccountAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ISourceAccountRepository>().AddAsync(
            new SourceAccount
            {
                Id = Guid.NewGuid(), Kind = SourceKind.Imap, AuthKind = SourceAuthKind.MicrosoftOAuth, DisplayName = "Microsoft",
                Host = MicrosoftMailboxDefaults.ImapHost, Port = MicrosoftMailboxDefaults.ImapPort, UseSsl = true, UserName = UserName,
                ProtectedSecret = "x", Folder = "INBOX", IsEnabled = true, CreatedUtc = DateTime.UtcNow,
            },
            CancellationToken.None);
    }
}
