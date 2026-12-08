// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Vault;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Net.Http.Headers;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The device routes of the vault extension on the real server. A paired browser reads the vault (also an empty one, with its vault id),
/// sets the wrapped key once per key version, reserves an entry, stores its ciphertext as the next version and deletes it; every refusal
/// names the word the extension reads. The routes answer 401 with a bearer challenge and an empty body only when the token is missing,
/// malformed, unknown or revoked or the request comes from another origin; the owner's cookie opens none of them and the device token
/// opens no other route. A refused request of a valid token and a fault of the device store are never 401, because the extension drops
/// its pairing on any 401. No route redirects, and only a 204 has an empty body.
/// </summary>
[TestFixture]
public class VaultDeviceApiTests
{
    private const string NotesPath = "/api/notes";
    private const string McpTokensPath = "/api/mcp/tokens";
    private const string VaultOverviewPath = "/api/vault";
    private const string DevicePrefixPath = "/api/vault/device";
    private const string NotAGuid = "not-a-guid";
    private const string Instagram = "instagram";
    private const string Discord = "discord";
    private const string UnofferedServiceKey = "telegram";
    private const string AuthorizationOfAnotherScheme = "Basic {0}";
    private const string MalformedToken = "distill_vault_too-short";
    private const string StoreFault = "The device store is not reachable in this test.";
    private const int CiphertextBytes = 64;
    private const int MinCiphertextBytes = 17;
    private const int MaxCiphertextBytes = 4096;
    private const int ReservedVersion = 0;
    private const int FirstVersion = 1;
    private const int SkippedVersion = 3;
    private const int EmptyVaultPropertyCount = 9;
    private const byte IvSeed = 7;
    private const byte CiphertextSeed = 9;

    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _factory = DistillApiFactory.StartOnKestrel();
        _client = VaultApiTestSupport.CreateExtensionClient(_factory);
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
    public async Task The_device_reads_an_empty_vault_with_its_vault_id_and_without_a_redirect()
    {
        var plainKey = await VaultApiTestSupport.PairAsync(_client);

        var response = await GetVaultResponseAsync(plainKey);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.Location.ShouldBeNull();
        var vault = await VaultApiTestSupport.ReadJsonAsync(response);
        vault.EnumerateObject().Count().ShouldBe(EmptyVaultPropertyCount);
        vault.GetProperty("vaultId").GetGuid().ShouldNotBe(Guid.Empty);
        vault.GetProperty("initialized").GetBoolean().ShouldBeFalse();
        vault.GetProperty("keyVersion").GetInt32().ShouldBe(0);
        vault.GetProperty("kdfAlgorithm").GetString().ShouldBe(VaultApiTestSupport.KdfAlgorithm);
        vault.GetProperty("kdfIterations").ValueKind.ShouldBe(JsonValueKind.Null);
        vault.GetProperty("kdfSalt").ValueKind.ShouldBe(JsonValueKind.Null);
        vault.GetProperty("wrapIv").ValueKind.ShouldBe(JsonValueKind.Null);
        vault.GetProperty("wrappedKey").ValueKind.ShouldBe(JsonValueKind.Null);
        vault.GetProperty("entries").GetArrayLength().ShouldBe(0);
        (await GetVaultAsync(plainKey)).GetProperty("vaultId").GetGuid().ShouldBe(vault.GetProperty("vaultId").GetGuid());
    }

    [Test]
    public async Task Without_a_token_a_device_route_is_401_with_a_bearer_challenge_and_an_empty_body()
    {
        var read = await _client.SendAsync(VaultApiTestSupport.Request(HttpMethod.Get, VaultApiTestSupport.VaultPath));
        var write = await _client.SendAsync(
            VaultApiTestSupport.Request(HttpMethod.Put, VaultApiTestSupport.KeyPath, body: VaultApiTestSupport.KeyBody()));

        await ShouldBeUnauthorizedAsync(read);
        await ShouldBeUnauthorizedAsync(write);
    }

    [Test]
    public async Task A_malformed_or_unknown_token_or_another_scheme_is_401()
    {
        var plainKey = await VaultApiTestSupport.PairAsync(_client);
        using var anotherScheme = VaultApiTestSupport.Request(HttpMethod.Get, VaultApiTestSupport.VaultPath);
        anotherScheme.Headers.TryAddWithoutValidation(HeaderNames.Authorization, string.Format(AuthorizationOfAnotherScheme, plainKey)).ShouldBeTrue();

        await ShouldBeUnauthorizedAsync(await GetVaultResponseAsync(MalformedToken));
        await ShouldBeUnauthorizedAsync(await GetVaultResponseAsync(VaultSecretGenerator.NewDeviceToken().PlainKey));
        await ShouldBeUnauthorizedAsync(await _client.SendAsync(anotherScheme));
        (await GetVaultResponseAsync(plainKey)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task The_owner_cookie_does_not_open_a_device_route()
    {
        using var owner = await _factory.CreateSignedInClientAsync();

        var read = await owner.GetAsync(VaultApiTestSupport.VaultPath);
        var write = await owner.SendAsync(new HttpRequestMessage(HttpMethod.Put, VaultApiTestSupport.KeyPath)
        {
            Content = JsonContent.Create(VaultApiTestSupport.KeyBody()),
        });

        await ShouldBeUnauthorizedAsync(read);
        await ShouldBeUnauthorizedAsync(write);
    }

    [TestCase(NotesPath)]
    [TestCase(McpTokensPath)]
    [TestCase(VaultOverviewPath)]
    public async Task The_device_token_does_not_open_an_owner_route(string ownerPath)
    {
        var plainKey = await VaultApiTestSupport.PairAsync(_client);

        var response = await _client.SendAsync(VaultApiTestSupport.Request(HttpMethod.Get, ownerPath, plainKey));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await GetVaultResponseAsync(plainKey)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task A_revoked_device_is_401_on_its_next_request()
    {
        var plainKey = await VaultApiTestSupport.PairAsync(_client);
        (await GetVaultResponseAsync(plainKey)).StatusCode.ShouldBe(HttpStatusCode.OK);
        await using (var context = TestDatabase.CreateContext())
        {
            var device = await context.VaultDevices.AsNoTracking().SingleAsync();
            (await new VaultDeviceRepository(context).RevokeAsync(device.Id, DateTime.UtcNow, CancellationToken.None)).ShouldBeTrue();
        }

        await ShouldBeUnauthorizedAsync(await GetVaultResponseAsync(plainKey));
    }

    [Test]
    public async Task A_request_from_another_origin_is_401_and_one_without_an_origin_passes()
    {
        var plainKey = await VaultApiTestSupport.PairAsync(_client);

        var otherExtension = await _client.SendAsync(VaultApiTestSupport.Request(
            HttpMethod.Put, VaultApiTestSupport.KeyPath, plainKey, VaultApiTestSupport.KeyBody(), VaultApiTestSupport.OtherExtensionOrigin));
        var webPage = await _client.SendAsync(VaultApiTestSupport.Request(
            HttpMethod.Get, VaultApiTestSupport.VaultPath, plainKey, origin: VaultApiTestSupport.WebOrigin));
        var withoutOrigin = await _client.SendAsync(VaultApiTestSupport.Request(
            HttpMethod.Get, VaultApiTestSupport.VaultPath, plainKey, origin: null));

        await ShouldBeUnauthorizedAsync(otherExtension);
        await ShouldBeUnauthorizedAsync(webPage);
        withoutOrigin.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await GetVaultAsync(plainKey)).GetProperty("initialized").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task The_use_of_a_device_is_written_and_no_log_line_carries_the_token()
    {
        var plainKey = await VaultApiTestSupport.PairAsync(_client);

        (await GetVaultResponseAsync(plainKey)).StatusCode.ShouldBe(HttpStatusCode.OK);
        await ShouldBeUnauthorizedAsync(await GetVaultResponseAsync(plainKey + "x"));

        await using var context = TestDatabase.CreateContext();
        (await context.VaultDevices.AsNoTracking().SingleAsync()).LastUsedUtc.ShouldNotBeNull();
        var logged = string.Join('\n', _factory.Logs.AllText);
        logged.ShouldNotContain(plainKey);
        logged.ShouldNotContain(VaultSecretGenerator.Hash(plainKey));
    }

    [Test]
    public async Task The_key_is_set_once_per_key_version_and_each_set_raises_the_version_by_one()
    {
        var plainKey = await VaultApiTestSupport.PairAsync(_client);

        var first = await PutKeyAsync(plainKey, VaultApiTestSupport.KeyBody());
        var repeated = await PutKeyAsync(plainKey, VaultApiTestSupport.KeyBody());

        first.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await first.Content.ReadAsStringAsync()).ShouldBeEmpty();
        await VaultApiTestSupport.ShouldBeRefusedAsync(repeated, HttpStatusCode.Conflict, "VersionConflict");
        var vault = await GetVaultAsync(plainKey);
        vault.GetProperty("initialized").GetBoolean().ShouldBeTrue();
        vault.GetProperty("keyVersion").GetInt32().ShouldBe(1);
        vault.GetProperty("kdfAlgorithm").GetString().ShouldBe(VaultApiTestSupport.KdfAlgorithm);
        vault.GetProperty("kdfIterations").GetInt32().ShouldBe(VaultApiTestSupport.KdfIterations);
        vault.GetProperty("kdfSalt").GetBytesFromBase64().ShouldBe(VaultApiTestSupport.Bytes(VaultApiTestSupport.SaltBytes, 1));
        vault.GetProperty("wrapIv").GetBytesFromBase64().ShouldBe(VaultApiTestSupport.Bytes(VaultApiTestSupport.IvBytes, 2));
        vault.GetProperty("wrappedKey").GetBytesFromBase64().ShouldBe(VaultApiTestSupport.Bytes(VaultApiTestSupport.WrappedKeyBytes, 3));
        (await PutKeyAsync(plainKey, VaultApiTestSupport.KeyBody(expectedKeyVersion: 1))).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await GetVaultAsync(plainKey)).GetProperty("keyVersion").GetInt32().ShouldBe(2);
    }

    [TestCase(599_999, VaultApiTestSupport.SaltBytes, VaultApiTestSupport.IvBytes, VaultApiTestSupport.WrappedKeyBytes, VaultApiTestSupport.KdfAlgorithm)]
    [TestCase(10_000_001, VaultApiTestSupport.SaltBytes, VaultApiTestSupport.IvBytes, VaultApiTestSupport.WrappedKeyBytes, VaultApiTestSupport.KdfAlgorithm)]
    [TestCase(VaultApiTestSupport.KdfIterations, 15, VaultApiTestSupport.IvBytes, VaultApiTestSupport.WrappedKeyBytes, VaultApiTestSupport.KdfAlgorithm)]
    [TestCase(VaultApiTestSupport.KdfIterations, VaultApiTestSupport.SaltBytes, 11, VaultApiTestSupport.WrappedKeyBytes, VaultApiTestSupport.KdfAlgorithm)]
    [TestCase(VaultApiTestSupport.KdfIterations, VaultApiTestSupport.SaltBytes, VaultApiTestSupport.IvBytes, 47, VaultApiTestSupport.KdfAlgorithm)]
    [TestCase(VaultApiTestSupport.KdfIterations, VaultApiTestSupport.SaltBytes, VaultApiTestSupport.IvBytes, VaultApiTestSupport.WrappedKeyBytes, "PBKDF2-SHA512")]
    public async Task Weak_or_misshapen_key_parameters_are_400_ParametersInvalid_and_store_nothing(
        int iterations, int saltBytes, int wrapIvBytes, int wrappedKeyBytes, string algorithm)
    {
        var plainKey = await VaultApiTestSupport.PairAsync(_client);

        var refused = await PutKeyAsync(
            plainKey, VaultApiTestSupport.KeyBody(0, algorithm, iterations, saltBytes, wrapIvBytes, wrappedKeyBytes));

        await VaultApiTestSupport.ShouldBeRefusedAsync(refused, HttpStatusCode.BadRequest, "ParametersInvalid");
        var vault = await GetVaultAsync(plainKey);
        vault.GetProperty("initialized").GetBoolean().ShouldBeFalse();
        vault.GetProperty("keyVersion").GetInt32().ShouldBe(0);
    }

    [Test]
    public async Task An_entry_is_reserved_then_stored_then_listed()
    {
        var plainKey = await VaultApiTestSupport.PairAsync(_client);
        var beforeTheKey = await ReserveAsync(plainKey, Instagram);
        (await PutKeyAsync(plainKey, VaultApiTestSupport.KeyBody())).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var reserved = await ReserveAsync(plainKey, Instagram);

        await VaultApiTestSupport.ShouldBeRefusedAsync(beforeTheKey, HttpStatusCode.Conflict, "VaultNotInitialized");
        reserved.StatusCode.ShouldBe(HttpStatusCode.Created);
        var reservedBody = await VaultApiTestSupport.ReadJsonAsync(reserved);
        reservedBody.EnumerateObject().Count().ShouldBe(1);
        var entryId = reservedBody.GetProperty("entryId").GetGuid();
        entryId.ShouldNotBe(Guid.Empty);
        var waiting = (await GetVaultAsync(plainKey)).GetProperty("entries").EnumerateArray().Single();
        waiting.GetProperty("id").GetGuid().ShouldBe(entryId);
        waiting.GetProperty("version").GetInt32().ShouldBe(ReservedVersion);
        waiting.GetProperty("iv").ValueKind.ShouldBe(JsonValueKind.Null);
        waiting.GetProperty("ciphertext").ValueKind.ShouldBe(JsonValueKind.Null);

        var stored = await StoreAsync(plainKey, entryId, FirstVersion, VaultApiTestSupport.IvBytes, CiphertextBytes);

        stored.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await stored.Content.ReadAsStringAsync()).ShouldBeEmpty();
        var listed = (await GetVaultAsync(plainKey)).GetProperty("entries").EnumerateArray().Single();
        listed.GetProperty("id").GetGuid().ShouldBe(entryId);
        listed.GetProperty("serviceKey").GetString().ShouldBe(Instagram);
        listed.GetProperty("version").GetInt32().ShouldBe(FirstVersion);
        listed.GetProperty("iv").GetBytesFromBase64().ShouldBe(VaultApiTestSupport.Bytes(VaultApiTestSupport.IvBytes, IvSeed));
        listed.GetProperty("ciphertext").GetBytesFromBase64().ShouldBe(VaultApiTestSupport.Bytes(CiphertextBytes, CiphertextSeed));
    }

    [Test]
    public async Task A_stored_entry_moves_only_to_its_next_version()
    {
        var plainKey = await PairWithKeyAsync();
        var entryId = await ReserveIdAsync(plainKey, Instagram);
        (await StoreAsync(plainKey, entryId, FirstVersion, VaultApiTestSupport.IvBytes, CiphertextBytes)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var skipped = await StoreAsync(plainKey, entryId, SkippedVersion, VaultApiTestSupport.IvBytes, CiphertextBytes);
        var repeated = await StoreAsync(plainKey, entryId, FirstVersion, VaultApiTestSupport.IvBytes, CiphertextBytes);
        var next = await StoreAsync(plainKey, entryId, FirstVersion + 1, VaultApiTestSupport.IvBytes, MaxCiphertextBytes);

        await VaultApiTestSupport.ShouldBeRefusedAsync(skipped, HttpStatusCode.Conflict, "VersionConflict");
        await VaultApiTestSupport.ShouldBeRefusedAsync(repeated, HttpStatusCode.Conflict, "VersionConflict");
        next.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await GetVaultAsync(plainKey)).GetProperty("entries").EnumerateArray().Single().GetProperty("version").GetInt32().ShouldBe(FirstVersion + 1);
    }

    [Test]
    public async Task A_service_key_is_refused_when_it_is_not_offered_or_already_taken()
    {
        var plainKey = await PairWithKeyAsync();
        await ReserveIdAsync(plainKey, Instagram);

        var unoffered = await ReserveAsync(plainKey, UnofferedServiceKey);
        var taken = await ReserveAsync(plainKey, Instagram);
        var another = await ReserveAsync(plainKey, Discord);

        await VaultApiTestSupport.ShouldBeRefusedAsync(unoffered, HttpStatusCode.BadRequest, "ServiceKeyInvalid");
        await VaultApiTestSupport.ShouldBeRefusedAsync(taken, HttpStatusCode.Conflict, "ServiceKeyTaken");
        another.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await GetVaultResponseAsync(plainKey)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [TestCase(VaultApiTestSupport.IvBytes, MinCiphertextBytes - 1)]
    [TestCase(VaultApiTestSupport.IvBytes, MaxCiphertextBytes + 1)]
    [TestCase(VaultApiTestSupport.IvBytes - 1, CiphertextBytes)]
    [TestCase(VaultApiTestSupport.IvBytes + 1, CiphertextBytes)]
    public async Task A_misshapen_ciphertext_is_400_CiphertextInvalid_and_the_entry_stays_reserved(int ivBytes, int ciphertextBytes)
    {
        var plainKey = await PairWithKeyAsync();
        var entryId = await ReserveIdAsync(plainKey, Instagram);

        var refused = await StoreAsync(plainKey, entryId, FirstVersion, ivBytes, ciphertextBytes);

        await VaultApiTestSupport.ShouldBeRefusedAsync(refused, HttpStatusCode.BadRequest, "CiphertextInvalid");
        (await GetVaultAsync(plainKey)).GetProperty("entries").EnumerateArray().Single().GetProperty("version").GetInt32().ShouldBe(ReservedVersion);
        (await StoreAsync(plainKey, entryId, FirstVersion, VaultApiTestSupport.IvBytes, MinCiphertextBytes)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task An_unknown_entry_is_404_and_the_token_stays_valid()
    {
        var plainKey = await PairWithKeyAsync();

        var stored = await StoreAsync(plainKey, Guid.NewGuid(), FirstVersion, VaultApiTestSupport.IvBytes, CiphertextBytes);
        var deleted = await _client.SendAsync(VaultApiTestSupport.Request(HttpMethod.Delete, EntryPath(Guid.NewGuid()), plainKey));

        stored.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        deleted.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await GetVaultResponseAsync(plainKey)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task An_entry_is_deleted_once()
    {
        var plainKey = await PairWithKeyAsync();
        var entryId = await ReserveIdAsync(plainKey, Instagram);
        (await StoreAsync(plainKey, entryId, FirstVersion, VaultApiTestSupport.IvBytes, CiphertextBytes)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var deleted = await _client.SendAsync(VaultApiTestSupport.Request(HttpMethod.Delete, EntryPath(entryId), plainKey));
        var again = await _client.SendAsync(VaultApiTestSupport.Request(HttpMethod.Delete, EntryPath(entryId), plainKey));

        deleted.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await deleted.Content.ReadAsStringAsync()).ShouldBeEmpty();
        again.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await GetVaultAsync(plainKey)).GetProperty("entries").GetArrayLength().ShouldBe(0);
        (await ReserveAsync(plainKey, Instagram)).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Test]
    public async Task A_fault_of_the_device_store_is_a_server_error_and_never_401()
    {
        var failing = Substitute.For<IVaultDeviceRepository>();
        failing.FindActiveByHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).ThrowsAsync(new InvalidOperationException(StoreFault));
        using var factory = new DistillApiFactory(services =>
        {
            services.RemoveAll<IVaultDeviceRepository>();
            services.AddScoped(_ => failing);
        });
        using var client = VaultApiTestSupport.CreateExtensionClient(factory);

        var response = await client.SendAsync(VaultApiTestSupport.Request(
            HttpMethod.Get, VaultApiTestSupport.VaultPath, VaultSecretGenerator.NewDeviceToken().PlainKey));

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        response.Headers.WwwAuthenticate.ShouldBeEmpty();
        await failing.Received(1).FindActiveByHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [TestCase("GET", "/api/vault/device/unknown")]
    [TestCase("GET", "/api/vault/device/vault/extra")]
    [TestCase("GET", "/api/vault/device")]
    [TestCase("GET", "/api/vault/device/")]
    [TestCase("GET", "/api/vault/device/pair")]
    [TestCase("PUT", "/api/vault/device/vault")]
    [TestCase("POST", "/api/vault/device/vault/key")]
    [TestCase("DELETE", "/api/vault/device/vault")]
    [TestCase("GET", "/api/vault/device/entries")]
    [TestCase("PUT", "/api/vault/device/entries")]
    [TestCase("GET", "/api/vault/device/entries/00000000-0000-0000-0000-000000000001")]
    [TestCase("POST", "/api/vault/device/entries/00000000-0000-0000-0000-000000000001")]
    [TestCase("PUT", "/api/vault/device/entries/" + NotAGuid)]
    [TestCase("DELETE", "/api/vault/device/entries/" + NotAGuid)]
    [TestCase("PATCH", "/api/vault/device/entries/00000000-0000-0000-0000-000000000001")]
    public async Task With_a_valid_token_an_unknown_path_a_wrong_verb_or_a_non_guid_id_is_404_and_the_pairing_stays_valid(string method, string path)
    {
        var plainKey = await VaultApiTestSupport.PairAsync(_client);

        var response = await _client.SendAsync(VaultApiTestSupport.Request(new HttpMethod(method), path, plainKey, body: new { }));

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound, $"{method} {path}");
        response.Headers.WwwAuthenticate.ShouldBeEmpty();
        response.Headers.Location.ShouldBeNull();
        (await GetVaultResponseAsync(plainKey)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [TestCase("GET", "/api/vault/device/unknown")]
    [TestCase("PUT", "/api/vault/device/vault")]
    [TestCase("DELETE", "/api/vault/device/entries/" + NotAGuid)]
    public async Task Without_a_token_or_with_an_unknown_one_an_unknown_device_path_is_401_with_a_bearer_challenge(string method, string path)
    {
        var plainKey = await VaultApiTestSupport.PairAsync(_client);
        using var owner = await _factory.CreateSignedInClientAsync();

        await ShouldBeUnauthorizedAsync(await _client.SendAsync(VaultApiTestSupport.Request(new HttpMethod(method), path)));
        await ShouldBeUnauthorizedAsync(await _client.SendAsync(
            VaultApiTestSupport.Request(new HttpMethod(method), path, VaultSecretGenerator.NewDeviceToken().PlainKey)));
        await ShouldBeUnauthorizedAsync(await owner.SendAsync(new HttpRequestMessage(new HttpMethod(method), path)));
        (await GetVaultResponseAsync(plainKey)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task A_longer_word_after_the_device_prefix_is_not_a_device_path()
    {
        var plainKey = await VaultApiTestSupport.PairAsync(_client);

        var response = await _client.SendAsync(VaultApiTestSupport.Request(HttpMethod.Get, DevicePrefixPath + "s", plainKey));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.WwwAuthenticate.ShouldBeEmpty();
    }

    private static string EntryPath(Guid id) => $"{VaultApiTestSupport.EntriesPath}/{id}";

    private static async Task ShouldBeUnauthorizedAsync(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.WwwAuthenticate.Single().Scheme.ShouldBe(VaultApiTestSupport.BearerScheme);
        response.Headers.Location.ShouldBeNull();
        (await response.Content.ReadAsStringAsync()).ShouldBeEmpty();
    }

    private Task<HttpResponseMessage> GetVaultResponseAsync(string plainKey) =>
        _client.SendAsync(VaultApiTestSupport.Request(HttpMethod.Get, VaultApiTestSupport.VaultPath, plainKey));

    private async Task<JsonElement> GetVaultAsync(string plainKey)
    {
        var response = await GetVaultResponseAsync(plainKey);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await VaultApiTestSupport.ReadJsonAsync(response);
    }

    private Task<HttpResponseMessage> PutKeyAsync(string plainKey, object body) =>
        _client.SendAsync(VaultApiTestSupport.Request(HttpMethod.Put, VaultApiTestSupport.KeyPath, plainKey, body));

    private async Task<string> PairWithKeyAsync()
    {
        var plainKey = await VaultApiTestSupport.PairAsync(_client);
        (await PutKeyAsync(plainKey, VaultApiTestSupport.KeyBody())).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        return plainKey;
    }

    private Task<HttpResponseMessage> ReserveAsync(string plainKey, string serviceKey) =>
        _client.SendAsync(VaultApiTestSupport.Request(HttpMethod.Post, VaultApiTestSupport.EntriesPath, plainKey, new { serviceKey }));

    private async Task<Guid> ReserveIdAsync(string plainKey, string serviceKey)
    {
        var response = await ReserveAsync(plainKey, serviceKey);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await VaultApiTestSupport.ReadJsonAsync(response)).GetProperty("entryId").GetGuid();
    }

    private Task<HttpResponseMessage> StoreAsync(string plainKey, Guid entryId, int version, int ivBytes, int ciphertextBytes) =>
        _client.SendAsync(VaultApiTestSupport.Request(
            HttpMethod.Put,
            EntryPath(entryId),
            plainKey,
            new
            {
                version,
                iv = VaultApiTestSupport.Bytes(ivBytes, IvSeed),
                ciphertext = VaultApiTestSupport.Bytes(ciphertextBytes, CiphertextSeed),
            }));
}
