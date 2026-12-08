// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Identity;
using Klacks.Distill.Tests.Infrastructure;
using Klacks.Distill.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

[TestFixture]
public class MicrosoftSignInSettingsApiTests
{
    private const string Path = "/api/microsoft-sign-in/settings";
    private const string ConfiguredId = "11111111-1111-1111-1111-111111111111";
    private const string OwnId = "22222222-2222-2222-2222-222222222222";
    private const string StartPath = "/api/microsoft-sign-ins";
    private const string ClientIdFieldFormat = "client_id={0}";
    private const string CachedAccessToken = "cached-access-token-marker-9d1c";
    private const string CachedGraphToken = "cached-graph-token-marker-4b7a";
    private const string CachedSecret = "cached-secret-marker-2e6f";
    private const int CachedLifetimeSeconds = 3600;
    private const string DeviceCodeAnswer =
        """{"device_code":"device-code-marker-7c2e","user_code":"USERCODE7","verification_uri":"https://microsoft.com/devicelogin","expires_in":900,"interval":5}""";

    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _factory = Start();
        _client = await _factory.CreateSignedInClientAsync();
    }

    [TearDown]
    public async Task TearDown()
    {
        _client.Dispose();
        _factory.Dispose();
        await TestDatabase.ResetAsync();
    }

    private static DistillApiFactory Start() => DistillApiFactory.StartOnKestrel(services =>
        services.Configure<MicrosoftSignInOptions>(options => options.ClientId = ConfiguredId));

    private static MicrosoftSignInOptions Effective(DistillApiFactory factory) =>
        factory.Services.GetRequiredService<IOptions<MicrosoftSignInOptions>>().Value;

    private IMicrosoftAccessTokenCache MailboxTokens() => _factory.Services.GetRequiredService<IMicrosoftAccessTokenCache>();

    private IMicrosoftGraphTokenCache GraphTokens() => _factory.Services.GetRequiredService<IMicrosoftGraphTokenCache>();

    private Guid CacheTokens()
    {
        var accountId = Guid.NewGuid();
        MailboxTokens().Store(accountId, CachedAccessToken, CachedLifetimeSeconds);
        GraphTokens().Store(accountId, CachedGraphToken, CachedLifetimeSeconds, CachedSecret);
        return accountId;
    }

    [Test]
    public async Task Without_a_session_the_settings_are_401()
    {
        using var anonymous = _factory.CreateGuardedClient();

        (await anonymous.GetAsync(Path)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.PutAsJsonAsync(Path, new { clientId = OwnId })).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.DeleteAsync(Path)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task At_first_the_sign_in_is_ready_with_the_standard()
    {
        var summary = await _client.GetFromJsonAsync<MicrosoftSignInSettingsSummary>(Path);

        summary!.Ready.ShouldBeTrue();
        summary.OwnClientId.ShouldBeNull();
    }

    [Test]
    public async Task An_own_id_is_saved_shown_and_used_at_once()
    {
        (await _client.PutAsJsonAsync(Path, new { clientId = OwnId })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var summary = await _client.GetFromJsonAsync<MicrosoftSignInSettingsSummary>(Path);
        summary!.OwnClientId.ShouldBe(OwnId);
        Effective(_factory).ClientId.ShouldBe(OwnId);
    }

    [Test]
    public async Task An_own_id_is_trimmed_before_it_is_stored()
    {
        (await _client.PutAsJsonAsync(Path, new { clientId = "  " + OwnId + " " })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        Effective(_factory).ClientId.ShouldBe(OwnId);
    }

    [Test]
    public async Task The_standard_comes_back_at_once()
    {
        await _client.PutAsJsonAsync(Path, new { clientId = OwnId });

        (await _client.DeleteAsync(Path)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await _client.GetFromJsonAsync<MicrosoftSignInSettingsSummary>(Path))!.OwnClientId.ShouldBeNull();
        Effective(_factory).ClientId.ShouldBe(ConfiguredId);
    }

    [Test]
    public async Task An_own_id_drops_the_access_tokens_issued_for_the_earlier_id()
    {
        var accountId = CacheTokens();

        (await _client.PutAsJsonAsync(Path, new { clientId = OwnId })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        MailboxTokens().TryGet(accountId).ShouldBeNull();
        GraphTokens().TryGet(accountId).ShouldBeNull();
    }

    [Test]
    public async Task Going_back_to_the_standard_drops_the_access_tokens_issued_for_the_own_id()
    {
        await _client.PutAsJsonAsync(Path, new { clientId = OwnId });
        var accountId = CacheTokens();

        (await _client.DeleteAsync(Path)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        MailboxTokens().TryGet(accountId).ShouldBeNull();
        GraphTokens().TryGet(accountId).ShouldBeNull();
    }

    [TestCase("")]
    [TestCase("has space")]
    [TestCase("semi;colon")]
    public async Task A_malformed_id_is_refused_and_nothing_changes(string malformed)
    {
        var accountId = CacheTokens();

        (await _client.PutAsJsonAsync(Path, new { clientId = malformed })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        Effective(_factory).ClientId.ShouldBe(ConfiguredId);
        MailboxTokens().TryGet(accountId).ShouldBe(CachedAccessToken);
        GraphTokens().TryGet(accountId).ShouldNotBeNull().AccessToken.ShouldBe(CachedGraphToken);
    }

    [Test]
    public async Task A_body_without_an_id_is_refused()
    {
        (await _client.PutAsJsonAsync(Path, new { })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        Effective(_factory).ClientId.ShouldBe(ConfiguredId);
    }

    [Test]
    public async Task A_sign_in_started_after_the_change_goes_to_Microsoft_with_the_own_id_without_a_restart()
    {
        var microsoft = new RecordingHttpMessageHandler(HttpStatusCode.OK, DeviceCodeAnswer);
        using var factory = DistillApiFactory.StartOnKestrel(services =>
        {
            services.Configure<MicrosoftSignInOptions>(options => options.ClientId = ConfiguredId);
            services.AddHttpClient(MicrosoftIdentityConstants.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => microsoft);
        });
        using var client = await factory.CreateSignedInClientAsync();
        var mailbox = new { displayName = "Outlook", mailboxAddress = "someone@outlook.com" };

        (await client.PostAsJsonAsync(StartPath, mailbox)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.PutAsJsonAsync(Path, new { clientId = OwnId })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await client.PostAsJsonAsync(StartPath, mailbox)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.DeleteAsync(Path)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await client.PostAsJsonAsync(StartPath, mailbox)).StatusCode.ShouldBe(HttpStatusCode.OK);

        microsoft.Bodies.Count.ShouldBe(3);
        microsoft.Bodies[0].ShouldContain(string.Format(ClientIdFieldFormat, ConfiguredId));
        microsoft.Bodies[1].ShouldContain(string.Format(ClientIdFieldFormat, OwnId));
        microsoft.Bodies[2].ShouldContain(string.Format(ClientIdFieldFormat, ConfiguredId));
    }

    [Test]
    public async Task An_own_id_survives_a_restart()
    {
        await _client.PutAsJsonAsync(Path, new { clientId = OwnId });

        using var second = Start();
        _ = second.Services;

        Effective(second).ClientId.ShouldBe(OwnId);
    }

    [Test]
    public async Task No_log_line_carries_the_own_id()
    {
        await _client.PutAsJsonAsync(Path, new { clientId = OwnId });
        await _client.DeleteAsync(Path);

        _factory.Logs.AllText.ShouldNotContain(text => text.Contains(OwnId));
    }
}
