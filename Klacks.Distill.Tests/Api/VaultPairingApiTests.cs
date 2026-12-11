// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Vault;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Tests.Integration;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Net.Http.Headers;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The pairing route of the vault extension on the real server: a waiting code is exchanged once for a device token (201 with a JSON
/// body, the database keeps only the hash), only for a request from a browser-extension origin and with the guard header; a wrong code
/// is refused and the fifth one burns the waiting code; a refusal for the origin, the name or the missing header never uses the code up;
/// a body over the limit is 413; the eleventh active browser is refused without using the code up; in the internet mode the route sits
/// behind the flood brake (429 with <c>Retry-After</c>, the code stays). The refusal words are the ones the extension reads.
/// </summary>
[TestFixture]
public class VaultPairingApiTests
{
    private const string JsonMediaType = "application/json";
    private const string NameWithControlCharacter = "Chrome\tBüro";
    private const string DeviceIdProperty = "deviceId";
    private const string PlainKeyProperty = "plainKey";
    private const int AnswerPropertyCount = 2;
    private const int TokenLength = 57;
    private const string PublicOrigin = "https://distill.klacks-software.ch";
    private const string ProxyNetwork = "172.30.0.0/24";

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
    public async Task Pairing_answers_201_with_the_device_id_and_the_token_and_stores_only_the_hash()
    {
        await VaultApiTestSupport.SeedPairingCodeAsync();

        var response = await VaultApiTestSupport.SendPairAsync(_client);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var body = await VaultApiTestSupport.ReadJsonAsync(response);
        body.EnumerateObject().Count().ShouldBe(AnswerPropertyCount);
        var deviceId = body.GetProperty(DeviceIdProperty).GetGuid();
        var plainKey = body.GetProperty(PlainKeyProperty).GetString()!;
        deviceId.ShouldNotBe(Guid.Empty);
        plainKey.ShouldStartWith(VaultApiTestSupport.TokenPrefix);
        plainKey.Length.ShouldBe(TokenLength);
        await using var context = TestDatabase.CreateContext();
        var stored = await context.VaultDevices.AsNoTracking().SingleAsync();
        stored.Id.ShouldBe(deviceId);
        stored.TokenHash.ShouldBe(VaultSecretGenerator.Hash(plainKey));
        stored.TokenHash.ShouldNotContain(plainKey);
        stored.Origin.ShouldBe(VaultApiTestSupport.ExtensionOrigin);
        stored.Name.ShouldBe(VaultApiTestSupport.DeviceName);
        string.Join('\n', _factory.Logs.AllText).ShouldNotContain(plainKey);
    }

    [TestCase(null)]
    [TestCase(VaultApiTestSupport.WebOrigin)]
    [TestCase("chrome-extension://abcdefghijklmnopabcdefghijklmnopq")]
    public async Task Pairing_without_an_extension_origin_is_403_OriginInvalid_and_keeps_the_code(string? origin)
    {
        await VaultApiTestSupport.SeedPairingCodeAsync();

        var refused = await VaultApiTestSupport.SendPairAsync(_client, origin: origin);

        await VaultApiTestSupport.ShouldBeRefusedAsync(refused, HttpStatusCode.Forbidden, "OriginInvalid");
        (await VaultApiTestSupport.SendPairAsync(_client)).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Test]
    public async Task A_wrong_code_is_403_CodeInvalid_and_the_fifth_one_burns_the_waiting_code()
    {
        await VaultApiTestSupport.SeedPairingCodeAsync();

        for (var attempt = 0; attempt < VaultDefaults.MaxPairingFailures; attempt++)
        {
            var wrong = await VaultApiTestSupport.SendPairAsync(_client, VaultApiTestSupport.WrongPairingCode);
            await VaultApiTestSupport.ShouldBeRefusedAsync(wrong, HttpStatusCode.Forbidden, "CodeInvalid");
        }

        var right = await VaultApiTestSupport.SendPairAsync(_client);
        await VaultApiTestSupport.ShouldBeRefusedAsync(right, HttpStatusCode.Forbidden, "CodeInvalid");
    }

    [Test]
    public async Task A_code_stored_as_its_plain_sha256_as_before_the_keyed_hash_cannot_be_used()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            var now = DateTime.UtcNow;
            await new ChannelVaultRepository(context).SetPairingCodeAsync(
                VaultSecretGenerator.Hash(VaultSecretGenerator.NormalizePairingCode(VaultApiTestSupport.PairingCode)!),
                now.AddMinutes(VaultDefaults.PairingCodeLifetimeMinutes),
                now,
                CancellationToken.None);
        }

        var refused = await VaultApiTestSupport.SendPairAsync(_client);

        await VaultApiTestSupport.ShouldBeRefusedAsync(refused, HttpStatusCode.Forbidden, "CodeInvalid");
        await using var check = TestDatabase.CreateContext();
        (await check.VaultDevices.AsNoTracking().CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task One_wrong_code_does_not_burn_the_waiting_code()
    {
        await VaultApiTestSupport.SeedPairingCodeAsync();

        var wrong = await VaultApiTestSupport.SendPairAsync(_client, VaultApiTestSupport.WrongPairingCode);

        wrong.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await VaultApiTestSupport.SendPairAsync(_client)).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Test]
    public async Task A_code_works_only_once()
    {
        await VaultApiTestSupport.SeedPairingCodeAsync();
        (await VaultApiTestSupport.SendPairAsync(_client)).StatusCode.ShouldBe(HttpStatusCode.Created);

        var second = await VaultApiTestSupport.SendPairAsync(_client);

        await VaultApiTestSupport.ShouldBeRefusedAsync(second, HttpStatusCode.Forbidden, "CodeInvalid");
    }

    [Test]
    public async Task Pairing_without_the_guard_header_is_403_with_an_empty_body_and_keeps_the_code()
    {
        await VaultApiTestSupport.SeedPairingCodeAsync();

        var refused = await VaultApiTestSupport.SendPairAsync(_client, guardHeader: false);

        refused.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await refused.Content.ReadAsStringAsync()).ShouldBeEmpty();
        (await VaultApiTestSupport.SendPairAsync(_client)).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Test]
    public async Task A_name_with_a_control_character_is_400_NameInvalid_and_keeps_the_code()
    {
        await VaultApiTestSupport.SeedPairingCodeAsync();

        var refused = await VaultApiTestSupport.SendPairAsync(_client, deviceName: NameWithControlCharacter);

        await VaultApiTestSupport.ShouldBeRefusedAsync(refused, HttpStatusCode.BadRequest, "NameInvalid");
        (await VaultApiTestSupport.SendPairAsync(_client)).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Test]
    public async Task A_body_over_the_limit_is_413_and_keeps_the_code()
    {
        await VaultApiTestSupport.SeedPairingCodeAsync();
        var filler = new string('a', SecretRequestLimits.MaxBodyBytes);
        using var request = VaultApiTestSupport.Request(HttpMethod.Post, VaultApiTestSupport.PairPath);
        request.Content = new StringContent(
            $"{{\"code\":\"{VaultApiTestSupport.PairingCode}\",\"deviceName\":\"{filler}\"}}", Encoding.UTF8, JsonMediaType);

        var refused = await _client.SendAsync(request);

        refused.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
        (await VaultApiTestSupport.SendPairAsync(_client)).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Test]
    public async Task The_eleventh_active_browser_is_409_TooManyDevices()
    {
        for (var index = 0; index < VaultDefaults.MaxActiveDevices; index++)
        {
            await VaultApiTestSupport.PairAsync(_client);
        }

        await VaultApiTestSupport.SeedPairingCodeAsync();
        var refused = await VaultApiTestSupport.SendPairAsync(_client);

        await VaultApiTestSupport.ShouldBeRefusedAsync(refused, HttpStatusCode.Conflict, "TooManyDevices");
    }

    [Test]
    public async Task At_the_device_limit_a_valid_code_is_409_and_still_works_after_a_revocation()
    {
        for (var index = 0; index < VaultDefaults.MaxActiveDevices; index++)
        {
            await VaultApiTestSupport.PairAsync(_client);
        }

        await VaultApiTestSupport.SeedPairingCodeAsync();
        var refused = await VaultApiTestSupport.SendPairAsync(_client);
        await VaultApiTestSupport.ShouldBeRefusedAsync(refused, HttpStatusCode.Conflict, "TooManyDevices");
        await using (var context = TestDatabase.CreateContext())
        {
            var devices = new VaultDeviceRepository(context);
            var oldest = (await devices.ListAsync(CancellationToken.None))[^1];
            (await devices.RevokeAsync(oldest.Id, DateTime.UtcNow, CancellationToken.None)).ShouldBeTrue();
        }

        (await VaultApiTestSupport.SendPairAsync(_client)).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Test]
    public async Task In_the_internet_mode_the_pairing_sits_behind_the_flood_brake()
    {
        await TestDatabase.RemoveOwnerAsync();
        var folder = Path.Combine(Path.GetTempPath(), $"distill-vault-brake-{Guid.NewGuid():N}");
        try
        {
            using var factory = new DistillApiFactory(
                settings: InternetModeApiTests.InternetSettings(Path.Combine(folder, SetupCodeRules.FileName), ProxyNetwork));
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri(PublicOrigin),
                AllowAutoRedirect = false,
                HandleCookies = false,
            });

            for (var request = 0; request < SessionRateLimit.PermitsPerWindow; request++)
            {
                var wrong = await VaultApiTestSupport.SendPairAsync(client, VaultApiTestSupport.WrongPairingCode);
                await VaultApiTestSupport.ShouldBeRefusedAsync(wrong, HttpStatusCode.Forbidden, "CodeInvalid");
            }

            await VaultApiTestSupport.SeedPairingCodeAsync();
            var refused = await VaultApiTestSupport.SendPairAsync(client);

            refused.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
            int.Parse(refused.Headers.GetValues(HeaderNames.RetryAfter).Single()).ShouldBeInRange(1, SessionRateLimit.WindowSeconds);
            (await refused.Content.ReadAsStringAsync()).ShouldBeEmpty();
            await using var context = TestDatabase.CreateContext();
            (await context.ChannelVaults.AsNoTracking().SingleAsync()).PairingCodeHash.ShouldNotBeNull();
        }
        finally
        {
            await TestDatabase.RemoveOwnerAsync();
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }
}
