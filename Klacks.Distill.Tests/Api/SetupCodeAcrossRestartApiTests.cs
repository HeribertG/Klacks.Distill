// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Tests.Integration;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The setup code of the internet mode on the real application across restarts (a new test server on the same code file): the code
/// survives a restart while the setup is open, <c>POST api/session/setup/code</c> checks it on its own (204 right, 403 wrong or missing,
/// 429 while blocked, 404 once an owner exists and in the local mode), a wrong check is counted like a wrong setup, a start with an
/// owner deletes a left-over code file, and reading the session state (as distill-setup-link does first) replaces a code older than
/// the maximum age.
/// </summary>
[TestFixture]
public class SetupCodeAcrossRestartApiTests
{
    private const string PublicOrigin = "https://distill.klacks-software.ch";
    private const string StatePath = "/api/session";
    private const string CodeCheckPath = "/api/session/setup/code";
    private const string ProxyNetwork = "172.30.0.0/24";
    private const string WrongCode = "AAAA-AAAA-AAAA-AAAA";
    private const string LeftOverCode = "ABCD-EFGH-JKMN-PQRS";

    private string _folder = null!;
    private string _codeFile = null!;
    private DistillApiFactory? _factory;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        _folder = Path.Combine(Path.GetTempPath(), $"distill-restart-{Guid.NewGuid():N}");
        _codeFile = Path.Combine(_folder, SetupCodeRules.FileName);
    }

    [TearDown]
    public async Task TearDown()
    {
        _factory?.Dispose();
        _factory = null;
        await TestDatabase.RemoveOwnerAsync();
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Test]
    public async Task The_setup_code_survives_a_restart_and_the_check_accepts_it()
    {
        using (var first = PublicClient(Start()))
        {
            (await first.GetAsync(StatePath)).StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        var code = File.ReadAllText(_codeFile).Trim();
        Restart();
        using var client = PublicClient(_factory!);

        (await CheckAsync(client, code)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        File.ReadAllText(_codeFile).Trim().ShouldBe(code);
        _factory!.Logs.AllText.ShouldNotContain(text => text.Contains(code, StringComparison.OrdinalIgnoreCase));
    }

    [Test]
    public async Task The_check_refuses_a_wrong_or_missing_code_and_counts_it_towards_the_block()
    {
        using var client = PublicClient(Start());
        var code = File.ReadAllText(_codeFile).Trim();

        (await CheckAsync(client, null)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        for (var attempt = 1; attempt < SetupCodeRules.MaxFailedAttempts; attempt++)
        {
            (await CheckAsync(client, WrongCode)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        var blocked = await CheckAsync(client, code);
        blocked.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        blocked.Headers.RetryAfter!.Delta.ShouldBe(TimeSpan.FromMinutes(SetupCodeRules.BlockMinutes));
    }

    [Test]
    public async Task The_check_is_404_once_an_owner_exists_and_a_restart_then_deletes_a_left_over_code_file()
    {
        using (var client = PublicClient(Start()))
        {
            var code = File.ReadAllText(_codeFile).Trim();
            (await InternetModeApiTests.SetupAsync(client, code)).StatusCode.ShouldBe(HttpStatusCode.OK);
            (await CheckAsync(client, code)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        File.WriteAllText(_codeFile, LeftOverCode);
        Restart();
        using var restarted = PublicClient(_factory!);
        (await restarted.GetAsync(StatePath)).StatusCode.ShouldBe(HttpStatusCode.OK);

        File.Exists(_codeFile).ShouldBeFalse();
        (await CheckAsync(restarted, LeftOverCode)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Reading_the_session_state_replaces_a_code_older_than_the_maximum_age()
    {
        var time = new AdjustableTimeProvider(DateTimeOffset.UtcNow);
        _factory = new DistillApiFactory(
            overrides: services => services.AddSingleton<TimeProvider>(time),
            settings: InternetModeApiTests.InternetSettings(_codeFile, ProxyNetwork));
        using var client = PublicClient(_factory);
        (await client.GetAsync(StatePath)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var code = File.ReadAllText(_codeFile).Trim();
        time.Advance(TimeSpan.FromDays(SetupCodeRules.MaxAgeDays - 1));
        (await client.GetAsync(StatePath)).StatusCode.ShouldBe(HttpStatusCode.OK);
        File.ReadAllText(_codeFile).Trim().ShouldBe(code);

        time.Advance(TimeSpan.FromDays(2));
        (await client.GetAsync(StatePath)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var renewed = File.ReadAllText(_codeFile).Trim();
        renewed.ShouldNotBe(code);
        (await CheckAsync(client, code)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await CheckAsync(client, renewed)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task The_check_is_404_in_the_local_mode()
    {
        _factory = new DistillApiFactory();
        using var client = _factory.CreateGuardedClient();

        (await client.PostAsJsonAsync(CodeCheckPath, new { setupCode = WrongCode })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private DistillApiFactory Start()
    {
        _factory = new DistillApiFactory(settings: InternetModeApiTests.InternetSettings(_codeFile, ProxyNetwork));
        return _factory;
    }

    private void Restart()
    {
        _factory?.Dispose();
        Start();
    }

    private static HttpClient PublicClient(DistillApiFactory factory)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri(PublicOrigin) });
        client.DefaultRequestHeaders.Add(RequestGuardHeaders.RequiredHeaderName, RequestGuardHeaders.RequiredHeaderValue);
        return client;
    }

    private static Task<HttpResponseMessage> CheckAsync(HttpClient client, string? code) =>
        client.PostAsJsonAsync(CodeCheckPath, new { setupCode = code });
}
