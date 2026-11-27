// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The settings stored through <c>PUT /api/settings</c> reach a real pass: the note language goes to the distiller and a budget of
/// zero stops every LLM call. Everything else of the pass is the real pipeline; only the mailbox, the distiller and the model lookup
/// are fakes.
/// </summary>
[TestFixture]
public class StoredSettingsPassTests
{
    private const string SettingsPath = "/api/settings";
    private const string AccountsPath = "/api/source-accounts";
    private const string RunPath = "/api/pipeline/run";
    private const string Language = "it";
    private const int Budget = 12_345;
    private const long FirstUid = 10;
    private const long SecondUid = 11;

    private static readonly DateTime Received = new(2026, 11, 26, 8, 0, 0, DateTimeKind.Utc);

    private FakeSourceReader _reader = null!;
    private FakeDistiller _distiller = null!;
    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _reader = new FakeSourceReader();
        _distiller = new FakeDistiller();
        _factory = new DistillApiFactory(services =>
        {
            services.AddSingleton<ISourceReader>(_reader);
            services.AddSingleton<IMessageDistiller>(_distiller);
            services.AddScoped<ILlmProviderFactory>(_ => new FakeLlmProviderFactory());
        });
        _client = await _factory.CreateSignedInClientAsync();
    }

    [TearDown]
    public void TearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Test]
    public async Task The_next_pass_writes_its_notes_in_the_stored_language_and_a_stored_budget_of_zero_stops_every_llm_call()
    {
        var accountId = await CreateAccountAsync();
        (await PutSettingsAsync(Language, Budget)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        _reader.MessagesByAccount[accountId] = [Message(FirstUid)];

        var first = await RunAsync();

        first.GetProperty("distilled").GetInt32().ShouldBe(1);
        _distiller.Languages.ShouldBe([Language]);

        (await PutSettingsAsync(Language, 0)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        _reader.MessagesByAccount[accountId] = [Message(FirstUid), Message(SecondUid)];

        var second = await RunAsync();

        second.GetProperty("distilled").GetInt32().ShouldBe(0);
        second.GetProperty("skippedForBudget").GetInt32().ShouldBe(1);
        _distiller.DistilledUids.ShouldBe([FirstUid]);
    }

    private async Task<Guid> CreateAccountAsync()
    {
        var body = new { displayName = "Mail", host = "imap.settings-pass.example", port = 993, useSsl = true, userName = "me", password = "secret" };
        var response = await _client.PostAsJsonAsync(AccountsPath, body);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return Guid.Parse((await response.Content.ReadAsStringAsync()).Trim('"'));
    }

    private Task<HttpResponseMessage> PutSettingsAsync(string language, int budget) =>
        _client.PutAsJsonAsync(SettingsPath, new { noteLanguage = language, dailyTokenBudget = budget });

    private async Task<JsonElement> RunAsync()
    {
        var response = await _client.PostAsync(RunPath, null);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();
    }

    private static SourceMessage Message(long uid) => new(
        uid, $"{FakeSourceReader.UidValidity}:{uid}", "Anna", "anna@example.org", $"Subject {uid}", Received, "Body", false, MessagePlatform.Mail);
}
