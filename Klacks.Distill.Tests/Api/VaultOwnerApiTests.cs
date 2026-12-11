// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Klacks.Distill.Api.Application.Vault;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Presentation.Security;
using Klacks.Distill.Tests.Integration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The owner's routes of the channel vault on the real server: the overview (also when no vault exists, and a read creates none), the
/// pairing code (shown once, stored only as a hash, usable by the extension), the device list with its last use, the revocation (the
/// device token is refused at its next request) and the deletion of the vault (a new vault id and no entries, the devices stay paired).
/// Every route needs the owner's session and a write needs the guard header; the pairing code and the deletion also need a fresh
/// sign-in and an unrestricted session, the revocation an unrestricted session. The device token opens none of these routes.
/// </summary>
[TestFixture]
public class VaultOwnerApiTests
{
    private const string OverviewPath = "/api/vault";
    private const string PairingCodePath = "/api/vault/pairing-code";
    private const string DevicesPath = "/api/vault/devices";
    private const string Instagram = "instagram";
    private const string Discord = "discord";
    private const string CodePattern = "^[0-9A-HJKMNP-TV-Z]{4}-[0-9A-HJKMNP-TV-Z]{4}$";
    private const string DevicesProperty = "devices";
    private const int PairingCodeToleranceSeconds = 60;
    private const int CiphertextBytes = 64;
    private const int FirstVersion = 1;
    private const byte IvSeed = 7;
    private const byte CiphertextSeed = 9;
    private const int OverviewPropertyCount = 3;
    private const int DeviceSummaryPropertyCount = 5;

    private DistillApiFactory _factory = null!;
    private HttpClient _owner = null!;
    private HttpClient _extension = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _factory = DistillApiFactory.StartOnKestrel();
        _owner = await _factory.CreateSignedInClientAsync();
        _extension = VaultApiTestSupport.CreateExtensionClient(_factory);
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _extension.Dispose();
        _owner.Dispose();
        _factory.Dispose();
    }

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task The_overview_without_a_vault_is_empty_and_a_read_creates_no_vault()
    {
        var response = await _owner.GetAsync(OverviewPath);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var overview = await VaultApiTestSupport.ReadJsonAsync(response);
        overview.EnumerateObject().Count().ShouldBe(OverviewPropertyCount);
        overview.GetProperty("initialized").GetBoolean().ShouldBeFalse();
        overview.GetProperty("entryCount").GetInt32().ShouldBe(0);
        overview.GetProperty(DevicesProperty).GetArrayLength().ShouldBe(0);
        await using var context = TestDatabase.CreateContext();
        (await context.ChannelVaults.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_pairing_code_is_201_shown_once_stored_only_as_a_hash_and_pairs_the_extension()
    {
        var response = await _owner.PostAsync(PairingCodePath, content: null);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var body = await VaultApiTestSupport.ReadJsonAsync(response);
        body.EnumerateObject().Select(property => property.Name).ShouldBe(["code", "expiresUtc"], ignoreOrder: true);
        var code = body.GetProperty("code").GetString()!;
        Regex.IsMatch(code, CodePattern).ShouldBeTrue(code);
        body.GetProperty("expiresUtc").GetDateTime().ShouldBe(
            DateTime.UtcNow.AddMinutes(VaultDefaults.PairingCodeLifetimeMinutes), TimeSpan.FromSeconds(PairingCodeToleranceSeconds));
        await using (var context = TestDatabase.CreateContext())
        {
            var stored = await context.ChannelVaults.AsNoTracking().SingleAsync();
            stored.PairingCodeHash.ShouldBe(VaultSecretGenerator.HashPairingCode(VaultSecretGenerator.NormalizePairingCode(code)!));
            stored.PairingCodeHash.ShouldNotBe(VaultSecretGenerator.Hash(VaultSecretGenerator.NormalizePairingCode(code)!));
            stored.PairingCodeHash.ShouldNotContain(code.Replace("-", string.Empty));
        }

        var paired = await VaultApiTestSupport.SendPairAsync(_extension, code);

        paired.StatusCode.ShouldBe(HttpStatusCode.Created, await paired.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task A_new_pairing_code_replaces_the_waiting_one()
    {
        var first = await CreateCodeAsync();
        var second = await CreateCodeAsync();

        (await VaultApiTestSupport.SendPairAsync(_extension, first)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await VaultApiTestSupport.SendPairAsync(_extension, second)).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Test]
    public async Task The_overview_lists_the_device_with_its_last_use_and_counts_only_stored_entries()
    {
        var plainKey = await PairAsync();
        var before = await ReadOverviewAsync();
        before.GetProperty(DevicesProperty).GetArrayLength().ShouldBe(1);
        var device = before.GetProperty(DevicesProperty)[0];
        device.EnumerateObject().Count().ShouldBe(DeviceSummaryPropertyCount);
        device.GetProperty("name").GetString().ShouldBe(VaultApiTestSupport.DeviceName);
        device.GetProperty("id").GetGuid().ShouldNotBe(Guid.Empty);
        device.GetProperty("createdUtc").GetDateTime().ShouldBe(DateTime.UtcNow, TimeSpan.FromMinutes(1));
        device.GetProperty("lastUsedUtc").ValueKind.ShouldBe(JsonValueKind.Null);
        device.GetProperty("revokedUtc").ValueKind.ShouldBe(JsonValueKind.Null);
        before.GetProperty("initialized").GetBoolean().ShouldBeFalse();

        await SetKeyAsync(plainKey);
        var stored = await ReserveAsync(plainKey, Instagram);
        await StoreAsync(plainKey, stored);
        await ReserveAsync(plainKey, Discord);
        var after = await ReadOverviewAsync();

        after.GetProperty(DevicesProperty)[0].GetProperty("lastUsedUtc").GetDateTime().ShouldBe(DateTime.UtcNow, TimeSpan.FromMinutes(1));
        after.GetProperty("initialized").GetBoolean().ShouldBeTrue();
        after.GetProperty("entryCount").GetInt32().ShouldBe(1);
    }

    [Test]
    public async Task The_overview_carries_no_secret_of_a_device_or_of_the_vault()
    {
        var plainKey = await PairAsync();
        await SetKeyAsync(plainKey);

        var text = await (await _owner.GetAsync(OverviewPath)).Content.ReadAsStringAsync();

        text.ShouldNotContain(plainKey);
        text.ShouldNotContain(VaultSecretGenerator.Hash(plainKey));
        text.ShouldNotContain(VaultApiTestSupport.ExtensionOrigin);
        text.ToLowerInvariant().ShouldNotContain("wrappedkey");
        text.ToLowerInvariant().ShouldNotContain("salt");
    }

    [Test]
    public async Task A_revoked_device_is_204_refused_at_its_next_request_and_stays_in_the_list()
    {
        var plainKey = await PairAsync();
        var id = (await ReadOverviewAsync()).GetProperty(DevicesProperty)[0].GetProperty("id").GetGuid();

        var revoked = await _owner.DeleteAsync($"{DevicesPath}/{id}");
        var again = await _owner.DeleteAsync($"{DevicesPath}/{id}");
        var unknown = await _owner.DeleteAsync($"{DevicesPath}/{Guid.NewGuid()}");

        revoked.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        again.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        unknown.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var vault = await _extension.SendAsync(VaultApiTestSupport.Request(HttpMethod.Get, VaultApiTestSupport.VaultPath, plainKey));
        vault.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await ReadOverviewAsync()).GetProperty(DevicesProperty)[0].GetProperty("revokedUtc").GetDateTime()
            .ShouldBe(DateTime.UtcNow, TimeSpan.FromMinutes(1));
    }

    [Test]
    public async Task Deleting_the_vault_is_204_gives_a_new_vault_id_and_no_entries_and_the_device_stays_paired()
    {
        var plainKey = await PairAsync();
        await SetKeyAsync(plainKey);
        await StoreAsync(plainKey, await ReserveAsync(plainKey, Instagram));
        var before = await ReadDeviceVaultAsync(plainKey);
        before.GetProperty("entries").GetArrayLength().ShouldBe(1);

        var response = await _owner.DeleteAsync(OverviewPath);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await response.Content.ReadAsStringAsync()).ShouldBeEmpty();
        var after = await ReadDeviceVaultAsync(plainKey);
        after.GetProperty("vaultId").GetGuid().ShouldNotBe(before.GetProperty("vaultId").GetGuid());
        after.GetProperty("initialized").GetBoolean().ShouldBeFalse();
        after.GetProperty("keyVersion").GetInt32().ShouldBe(0);
        after.GetProperty("entries").GetArrayLength().ShouldBe(0);
        var overview = await ReadOverviewAsync();
        overview.GetProperty("initialized").GetBoolean().ShouldBeFalse();
        overview.GetProperty("entryCount").GetInt32().ShouldBe(0);
        overview.GetProperty(DevicesProperty).GetArrayLength().ShouldBe(1);
    }

    [Test]
    public async Task Deleting_a_vault_that_does_not_exist_is_204()
    {
        var response = await _owner.DeleteAsync(OverviewPath);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task Without_a_session_every_route_is_401_and_the_device_token_opens_none()
    {
        var plainKey = await PairAsync();
        using var anonymous = _factory.CreateGuardedClient();
        var id = (await ReadOverviewAsync()).GetProperty(DevicesProperty)[0].GetProperty("id").GetGuid();

        var requests = new Func<HttpClient, Task<HttpResponseMessage>>[]
        {
            client => client.GetAsync(OverviewPath),
            client => client.PostAsync(PairingCodePath, content: null),
            client => client.DeleteAsync($"{DevicesPath}/{id}"),
            client => client.DeleteAsync(OverviewPath),
        };
        foreach (var send in requests)
        {
            (await send(anonymous)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        foreach (var (method, path) in new[]
                 {
                     (HttpMethod.Get, OverviewPath), (HttpMethod.Post, PairingCodePath), (HttpMethod.Delete, $"{DevicesPath}/{id}"),
                     (HttpMethod.Delete, OverviewPath),
                 })
        {
            var response = await _extension.SendAsync(VaultApiTestSupport.Request(method, path, plainKey));
            response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, $"{method} {path}");
        }

        (await ReadOverviewAsync()).GetProperty(DevicesProperty)[0].GetProperty("revokedUtc").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task A_write_without_the_guard_header_is_403_and_changes_nothing()
    {
        var plainKey = await PairAsync();
        await SetKeyAsync(plainKey);
        var id = (await ReadOverviewAsync()).GetProperty(DevicesProperty)[0].GetProperty("id").GetGuid();
        using var unguarded = await _factory.CreateSignedInClientAsync(guarded: false);

        (await unguarded.PostAsync(PairingCodePath, content: null)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await unguarded.DeleteAsync($"{DevicesPath}/{id}")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await unguarded.DeleteAsync(OverviewPath)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        await using var context = TestDatabase.CreateContext();
        var vault = await context.ChannelVaults.AsNoTracking().SingleAsync();
        vault.PairingCodeHash.ShouldBeNull();
        vault.IsInitialized.ShouldBeTrue();
        (await context.VaultDevices.AsNoTracking().SingleAsync()).RevokedUtc.ShouldBeNull();
    }

    [Test]
    public void The_owner_writes_need_their_session_policies()
    {
        var policies = _factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.RoutePattern.RawText!.TrimStart('/').StartsWith("api/vault", StringComparison.Ordinal)
                && !endpoint.RoutePattern.RawText!.TrimStart('/').StartsWith("api/vault/device/", StringComparison.Ordinal))
            .ToDictionary(
                endpoint => $"{endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods.Single()} "
                    + endpoint.RoutePattern.RawText!.TrimStart('/'),
                endpoint => endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(data => data.Policy).ToList());

        policies.Keys.ShouldBe(
            ["GET api/vault", "GET api/vault/extension", "POST api/vault/pairing-code", "DELETE api/vault/devices/{id:guid}", "DELETE api/vault"],
            ignoreOrder: true);
        policies["GET api/vault"].ShouldBeEmpty();
        policies["GET api/vault/extension"].ShouldBeEmpty();
        policies["POST api/vault/pairing-code"].ShouldBe([UnrestrictedSessionRequirement.PolicyName]);
        policies["DELETE api/vault/devices/{id:guid}"].ShouldBe([UnrestrictedSessionRequirement.SessionPolicyName]);
        policies["DELETE api/vault"].ShouldBe([UnrestrictedSessionRequirement.PolicyName]);
    }

    private async Task<string> CreateCodeAsync()
    {
        var response = await _owner.PostAsync(PairingCodePath, content: null);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await VaultApiTestSupport.ReadJsonAsync(response)).GetProperty("code").GetString()!;
    }

    private async Task<string> PairAsync()
    {
        var response = await VaultApiTestSupport.SendPairAsync(_extension, await CreateCodeAsync());
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await VaultApiTestSupport.ReadJsonAsync(response)).GetProperty("plainKey").GetString()!;
    }

    private async Task<JsonElement> ReadOverviewAsync()
    {
        var response = await _owner.GetAsync(OverviewPath);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await VaultApiTestSupport.ReadJsonAsync(response);
    }

    private async Task<JsonElement> ReadDeviceVaultAsync(string plainKey)
    {
        var response = await _extension.SendAsync(VaultApiTestSupport.Request(HttpMethod.Get, VaultApiTestSupport.VaultPath, plainKey));
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await VaultApiTestSupport.ReadJsonAsync(response);
    }

    private async Task SetKeyAsync(string plainKey)
    {
        var response = await _extension.SendAsync(
            VaultApiTestSupport.Request(HttpMethod.Put, VaultApiTestSupport.KeyPath, plainKey, VaultApiTestSupport.KeyBody()));
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private async Task<Guid> ReserveAsync(string plainKey, string serviceKey)
    {
        var response = await _extension.SendAsync(
            VaultApiTestSupport.Request(HttpMethod.Post, VaultApiTestSupport.EntriesPath, plainKey, new { serviceKey }));
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await VaultApiTestSupport.ReadJsonAsync(response)).GetProperty("entryId").GetGuid();
    }

    private async Task StoreAsync(string plainKey, Guid entryId)
    {
        var response = await _extension.SendAsync(VaultApiTestSupport.Request(
            HttpMethod.Put,
            $"{VaultApiTestSupport.EntriesPath}/{entryId}",
            plainKey,
            new
            {
                version = FirstVersion,
                iv = VaultApiTestSupport.Bytes(VaultApiTestSupport.IvBytes, IvSeed),
                ciphertext = VaultApiTestSupport.Bytes(CiphertextBytes, CiphertextSeed),
            }));
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }
}
