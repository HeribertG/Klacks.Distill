// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The MCP management routes on the real server: a token is created once with its string, the list never shows the string or the hash
/// and carries the state and the call count, a revocation is stored and kept in the list, every refusal names its code, the main switch
/// is off until the owner turns it on and cannot be turned on when the configuration forbids MCP, and every route needs the owner's
/// session (a bearer header alone is not enough) and a write needs the guard header.
/// </summary>
[TestFixture]
public class McpTokensApiTests
{
    private const string TokensPath = "/api/mcp/tokens";
    private const string SettingsPath = "/api/mcp/settings";
    private const string Label = "Claude on my laptop";
    private const string CodeProperty = "result";
    private const string PlainKeyProperty = "plainKey";
    private const int LabelTooLong = FieldLimits.McpLabelLength + 1;
    private const int CallsSeeded = 3;
    private const int LifetimeToleranceSeconds = 60;

    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _factory = DistillApiFactory.StartOnKestrel();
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
    public async Task A_created_token_answers_201_with_the_string_once_and_a_lifetime_of_ninety_days()
    {
        var response = await _client.PostAsJsonAsync(TokensPath, new { label = Label, masking = "Masked" });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        var plainKey = body.GetProperty(PlainKeyProperty).GetString()!;
        plainKey.ShouldStartWith(McpDefaults.TokenPrefix);
        body.GetProperty("displaySuffix").GetString().ShouldBe(plainKey[^FieldLimits.McpDisplaySuffixLength..]);
        body.GetProperty("label").GetString().ShouldBe(Label);
        body.GetProperty("masking").GetString().ShouldBe("Masked");
        body.GetProperty("accessMode").GetString().ShouldBe("Read");
        var created = body.GetProperty("createdUtc").GetDateTime();
        body.GetProperty("expiresUtc").GetDateTime().ShouldBe(created.AddDays(McpDefaults.PersonalTokenLifetimeDays), TimeSpan.FromSeconds(LifetimeToleranceSeconds));
    }

    [Test]
    public async Task The_database_holds_the_hash_and_never_the_string()
    {
        var plainKey = await CreateAsync();

        await using var context = TestDatabase.CreateContext();
        var stored = await context.McpAccessTokens.AsNoTracking().SingleAsync();
        stored.TokenHash.ShouldNotBe(plainKey);
        stored.TokenHash.Length.ShouldBe(FieldLimits.McpTokenHashLength);
        stored.DisplaySuffix.ShouldBe(plainKey[^FieldLimits.McpDisplaySuffixLength..]);
        stored.Kind.ShouldBe(McpTokenKind.Personal);
        stored.OwnerId.ShouldBe(SingleRowIds.OwnerAccount);
    }

    [TestCase("")]
    [TestCase("   ")]
    [TestCase("bad\tlabel")]
    public async Task A_label_that_is_empty_or_holds_a_control_character_is_400_LabelInvalid(string label)
    {
        var response = await _client.PostAsJsonAsync(TokensPath, new { label });

        await ShouldBeRefusedAsync(response, HttpStatusCode.BadRequest, nameof(CreateMcpTokenResult.LabelInvalid));
    }

    [Test]
    public async Task A_label_over_sixty_characters_is_400_LabelInvalid()
    {
        var response = await _client.PostAsJsonAsync(TokensPath, new { label = new string('a', LabelTooLong) });

        await ShouldBeRefusedAsync(response, HttpStatusCode.BadRequest, nameof(CreateMcpTokenResult.LabelInvalid));
    }

    [Test]
    public async Task The_access_mode_read_and_propose_is_400_AccessModeNotAvailable()
    {
        var response = await _client.PostAsJsonAsync(TokensPath, new { label = Label, accessMode = "ReadAndPropose" });

        await ShouldBeRefusedAsync(response, HttpStatusCode.BadRequest, nameof(CreateMcpTokenResult.AccessModeNotAvailable));
    }

    [Test]
    public async Task The_eleventh_active_token_is_409_TooManyTokens()
    {
        for (var index = 0; index < McpDefaults.MaxActiveTokens; index++)
        {
            await CreateAsync();
        }

        var response = await _client.PostAsJsonAsync(TokensPath, new { label = Label });

        await ShouldBeRefusedAsync(response, HttpStatusCode.Conflict, nameof(CreateMcpTokenResult.TooManyTokens));
    }

    [Test]
    public async Task A_revoked_token_no_longer_counts_toward_the_limit()
    {
        for (var index = 0; index < McpDefaults.MaxActiveTokens; index++)
        {
            await CreateAsync();
        }

        Guid firstId;
        await using (var context = TestDatabase.CreateContext())
        {
            firstId = (await context.McpAccessTokens.AsNoTracking().OrderBy(token => token.CreatedUtc).FirstAsync()).Id;
        }

        (await _client.DeleteAsync($"{TokensPath}/{firstId}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await _client.PostAsJsonAsync(TokensPath, new { label = Label })).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Test]
    public async Task The_list_shows_state_and_call_count_but_never_the_string_or_the_hash()
    {
        var plainKey = await CreateAsync();
        var otherKey = await CreateAsync();
        await using (var context = TestDatabase.CreateContext())
        {
            var first = await context.McpAccessTokens.AsNoTracking().OrderBy(token => token.CreatedUtc).FirstAsync();
            await SeedCallsAsync(context, first.Id, CallsSeeded);
        }

        var all = await _client.GetStringAsync(TokensPath);

        var list = JsonDocument.Parse(all).RootElement;
        list.GetArrayLength().ShouldBe(2);
        list.EnumerateArray().Sum(token => token.GetProperty("callsLast30Days").GetInt32()).ShouldBe(CallsSeeded);
        list.EnumerateArray().Select(token => token.GetProperty("state").GetString()).ShouldAllBe(state => state == nameof(McpTokenState.Active));
        list.EnumerateArray().Any(token => token.TryGetProperty(PlainKeyProperty, out var _)).ShouldBeFalse();
        SecretLeakScan.FindLeak([("plain key", plainKey), ("plain key", otherKey)], [], [all], _factory.Logs.Entries).ShouldBeNull();
    }

    [Test]
    public async Task A_revoked_token_is_204_stays_in_the_list_as_revoked_and_a_second_revocation_is_204_too()
    {
        await CreateAsync();
        Guid id;
        await using (var context = TestDatabase.CreateContext())
        {
            id = (await context.McpAccessTokens.AsNoTracking().SingleAsync()).Id;
        }

        (await _client.DeleteAsync($"{TokensPath}/{id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _client.DeleteAsync($"{TokensPath}/{id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var list = JsonDocument.Parse(await _client.GetStringAsync(TokensPath)).RootElement;
        list.GetArrayLength().ShouldBe(1);
        list[0].GetProperty("state").GetString().ShouldBe(nameof(McpTokenState.Revoked));
        list[0].GetProperty("revokedUtc").ValueKind.ShouldNotBe(JsonValueKind.Null);
    }

    [Test]
    public async Task Revoking_an_unknown_id_is_404()
    {
        (await _client.DeleteAsync($"{TokensPath}/{Guid.NewGuid()}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task The_main_switch_is_off_until_it_is_turned_on_and_can_be_turned_off_again()
    {
        (await ReadSettingsAsync()).GetProperty("enabled").GetBoolean().ShouldBeFalse();

        (await _client.PutAsJsonAsync(SettingsPath, new { enabled = true })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var on = await ReadSettingsAsync();
        on.GetProperty("enabled").GetBoolean().ShouldBeTrue();
        on.GetProperty("allowedByConfiguration").GetBoolean().ShouldBeTrue();

        (await _client.PutAsJsonAsync(SettingsPath, new { enabled = false })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await ReadSettingsAsync()).GetProperty("enabled").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task With_the_configuration_hard_off_the_switch_cannot_be_turned_on()
    {
        using var restricted = DistillApiFactory.StartOnKestrel(services => services.Configure<McpOptions>(options => options.Allowed = false));
        using var client = await restricted.CreateSignedInClientAsync();

        var response = await client.PutAsJsonAsync(SettingsPath, new { enabled = true });

        await ShouldBeRefusedAsync(response, HttpStatusCode.Conflict, nameof(UpdateMcpSettingsResult.DisabledByConfiguration));
        var settings = JsonDocument.Parse(await client.GetStringAsync(SettingsPath)).RootElement;
        settings.GetProperty("enabled").GetBoolean().ShouldBeFalse();
        settings.GetProperty("allowedByConfiguration").GetBoolean().ShouldBeFalse();
        await using var context = TestDatabase.CreateContext();
        (await context.McpSettings.AnyAsync()).ShouldBeFalse();
    }

    [Test]
    public async Task Without_a_session_every_route_is_401_also_with_a_bearer_header()
    {
        using var anonymous = _factory.CreateGuardedClient();
        using var bearer = _factory.CreateGuardedClient();
        bearer.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await CreateAsync());
        var id = Guid.NewGuid();

        foreach (var client in new[] { anonymous, bearer })
        {
            (await client.GetAsync(TokensPath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
            (await client.PostAsJsonAsync(TokensPath, new { label = Label })).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
            (await client.DeleteAsync($"{TokensPath}/{id}")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
            (await client.GetAsync(SettingsPath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
            (await client.PutAsJsonAsync(SettingsPath, new { enabled = true })).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }
    }

    [Test]
    public async Task A_write_without_the_guard_header_is_403_and_changes_nothing()
    {
        using var unguarded = await _factory.CreateSignedInClientAsync(guarded: false);

        (await unguarded.PostAsJsonAsync(TokensPath, new { label = Label })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await unguarded.DeleteAsync($"{TokensPath}/{Guid.NewGuid()}")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await unguarded.PutAsJsonAsync(SettingsPath, new { enabled = true })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        await using var context = TestDatabase.CreateContext();
        (await context.McpAccessTokens.AnyAsync()).ShouldBeFalse();
        (await context.McpSettings.AnyAsync()).ShouldBeFalse();
    }

    private async Task<string> CreateAsync()
    {
        var response = await _client.PostAsJsonAsync(TokensPath, new { label = Label });
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty(PlainKeyProperty).GetString()!;
    }

    private async Task<JsonElement> ReadSettingsAsync() => JsonDocument.Parse(await _client.GetStringAsync(SettingsPath)).RootElement;

    private static async Task ShouldBeRefusedAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        response.StatusCode.ShouldBe(status);
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty(CodeProperty).GetString().ShouldBe(code);
    }

    private static async Task SeedCallsAsync(DistillDbContext context, Guid tokenId, int count)
    {
        for (var index = 0; index < count; index++)
        {
            context.McpCallLog.Add(new McpCallLogEntry
            {
                Id = Guid.NewGuid(),
                OccurredUtc = DateTime.UtcNow,
                TokenId = tokenId,
                Method = McpCallMethod.ToolsCall,
                Outcome = McpCallOutcome.Ok,
                ProtocolEra = McpProtocolEra.Modern,
            });
        }

        await context.SaveChangesAsync();
    }
}
