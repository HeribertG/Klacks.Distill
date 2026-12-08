// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.LinkedDevices;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Tests.Integration;
using Klacks.Distill.Tests.LinkedDevices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;
using Klacks.Distill.Api.Infrastructure.LinkedDevices.Install;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The linking routes through the real application with the in-process fake helper: every answer of the contract table of Task C4a
/// has its own status and body kind, the link data appears only in the step answer, and every route needs the session and the
/// request header.
/// </summary>
[TestFixture]
public class LinkedDeviceLinkApiTests
{
    private const string LinksPath = "/api/linked-device-links";
    private const string JsonMediaType = "application/json";

    private string _binaryFolder = null!;
    private string _binary = null!;
    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        _binaryFolder = Path.Combine(Path.GetTempPath(), $"distill-link-api-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_binaryFolder);
        _binary = Path.Combine(_binaryFolder, "distill-wa");
        File.WriteAllBytes(_binary, [1]);
        var sha = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(_binary)));
        _factory = new DistillApiFactory(services =>
        {
            services.PostConfigure<LinkedDeviceHelperOptions>(options =>
            {
                options.WhatsApp = new HelperBinaryOptions { Path = _binary, Sha256 = sha };
            });
            services.RemoveAll<IFileWriteAccessInspector>();
            services.AddSingleton<IFileWriteAccessInspector>(new PermissiveFileWriteAccessInspector());
        });
        _factory.HelperLauncher.Create = _ =>
        {
            var helper = new FakeHelper();
            var respond = helper.Respond;
            helper.Respond = line => FakeHelper.TypeOf(line) switch
            {
                "start" => ["{\"t\":\"state\",\"state\":\"notLinked\"}"],
                "link" => ["{\"t\":\"linkStep\",\"display\":\"code\",\"data\":\"CODE-SECRET-77\",\"expiresUtc\":\"2030-01-01T00:00:00Z\"}"],
                _ => respond(line),
            };
            return helper;
        };
        _client = await _factory.CreateSignedInClientAsync();
    }

    [TearDown]
    public async Task TearDown()
    {
        _client.Dispose();
        _factory.Dispose();
        await TestDatabase.RemoveOwnerAsync();
        Directory.Delete(_binaryFolder, recursive: true);
    }

    [Test]
    public async Task A_code_link_answers_its_id_then_its_step_with_the_data_and_cancel_ends_it()
    {
        var started = await _client.PostAsJsonAsync(LinksPath, new { network = "WhatsApp", method = "Code", phone = "+41790000042", notBusinessConfirmed = true });
        started.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = JsonDocument.Parse(await started.Content.ReadAsStringAsync()).RootElement;
        var linkId = body.GetProperty("linkId").GetGuid();
        body.GetProperty("expiresUtc").GetDateTime().ShouldBeGreaterThan(DateTime.UtcNow);

        var step = await PollAsync(linkId, "Step");
        step.GetProperty("display").GetString().ShouldBe("Code");
        step.GetProperty("data").GetString().ShouldBe("CODE-SECRET-77");

        (await _client.PostAsync($"{LinksPath}/{linkId}/cancel", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var failed = await PollAsync(linkId, "Failed");
        failed.GetProperty("reason").GetString().ShouldBe("Cancelled");
        (!failed.TryGetProperty("data", out var data) || data.ValueKind == JsonValueKind.Null).ShouldBeTrue();
        (await _client.PostAsync($"{LinksPath}/{linkId}/cancel", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task A_linked_helper_answers_done_with_the_new_account_and_no_data()
    {
        var started = await _client.PostAsJsonAsync(LinksPath, new { network = "WhatsApp", method = "Qr", notBusinessConfirmed = true });
        var linkId = JsonDocument.Parse(await started.Content.ReadAsStringAsync()).RootElement.GetProperty("linkId").GetGuid();
        await PollAsync(linkId, "Step");

        await _factory.HelperLauncher.Last.SendAsync(
            "{\"t\":\"linked\",\"self\":{\"key\":\"" + LinkedDeviceTestData.SelfKey + "\",\"name\":\"Owner\",\"phoneLast2\":\"42\"}}");
        var done = await PollAsync(linkId, "Done");

        done.GetProperty("accountId").GetGuid().ShouldNotBe(Guid.Empty);
        done.GetProperty("renewed").GetBoolean().ShouldBeFalse();
        (!done.TryGetProperty("data", out var data) || data.ValueKind == JsonValueKind.Null).ShouldBeTrue();
    }

    [Test]
    public async Task A_second_start_answers_429_link_pending()
    {
        (await _client.PostAsJsonAsync(LinksPath, new { network = "WhatsApp", method = "Qr", notBusinessConfirmed = true })).StatusCode.ShouldBe(HttpStatusCode.OK);

        var second = await _client.PostAsJsonAsync(LinksPath, new { network = "WhatsApp", method = "Qr", notBusinessConfirmed = true });

        second.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        (await second.Content.ReadAsStringAsync()).ShouldBe("{\"kind\":\"LinkPending\"}");
    }

    [Test]
    public async Task A_missing_signal_helper_answers_409_helper_missing_with_its_reason()
    {
        var answer = await _client.PostAsJsonAsync(LinksPath, new { network = "Signal", method = "Qr", notBusinessConfirmed = false });

        answer.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await answer.Content.ReadAsStringAsync()).ShouldBe(SignalHelperAssets.ForCurrentMachine() is null
            ? "{\"kind\":\"HelperMissing\",\"reason\":\"NotConfigured\"}"
            : "{\"kind\":\"HelperMissing\",\"reason\":\"FileMissing\"}");
    }

    [Test]
    public async Task A_helper_with_another_checksum_answers_409_helper_rejected_with_its_reason()
    {
        File.WriteAllBytes(_binary, [2]);

        var answer = await _client.PostAsJsonAsync(LinksPath, new { network = "WhatsApp", method = "Qr", notBusinessConfirmed = true });

        answer.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await answer.Content.ReadAsStringAsync()).ShouldBe("{\"kind\":\"HelperRejected\",\"reason\":\"HashMismatch\"}");
        _factory.HelperLauncher.Started.ShouldBeEmpty();
    }

    [TestCase("{\"network\":\"WhatsApp\",\"method\":\"Qr\",\"notBusinessConfirmed\":false}")]
    [TestCase("{\"network\":\"Telegram\",\"method\":\"Qr\",\"notBusinessConfirmed\":true}")]
    [TestCase("{\"network\":\"WhatsApp\",\"notBusinessConfirmed\":true}")]
    [TestCase("{\"network\":\"WhatsApp\",\"method\":\"Code\",\"phone\":\"41790000042\",\"notBusinessConfirmed\":true}")]
    [TestCase("{\"network\":\"WhatsApp\",\"method\":\"Qr\",\"notBusinessConfirmed\":true,\"iconKey\":\"nope\"}")]
    [TestCase("{\"network\":\"WhatsApp\",\"method\":\"Qr\",\"notBusinessConfirmed\":true,\"displayName\":\" \\u200B \"}")]
    public async Task A_malformed_start_answers_400_and_starts_nothing(string body)
    {
        var answer = await _client.PostAsync(LinksPath, new StringContent(body, Encoding.UTF8, JsonMediaType));

        answer.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        _factory.HelperLauncher.Started.ShouldBeEmpty();
    }

    [Test]
    public async Task Unknown_links_answer_404_and_the_relink_answers_have_their_own_status()
    {
        (await _client.GetAsync($"{LinksPath}/{Guid.NewGuid()}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await _client.PostAsync($"{LinksPath}/{Guid.NewGuid()}/cancel", null)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await _client.PostAsJsonAsync($"{LinksPath}/accounts/{Guid.NewGuid()}", new { method = "Qr" })).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var mailbox = await _client.PostAsync(
            "/api/source-accounts",
            new StringContent(
                "{\"displayName\":\"A\",\"host\":\"imap.link-test.example\",\"port\":993,\"useSsl\":true,\"userName\":\"u\",\"password\":\"p\"}",
                Encoding.UTF8,
                JsonMediaType));
        var mailboxId = Guid.Parse((await mailbox.Content.ReadAsStringAsync()).Trim('"'));
        var notLinkedDevice = await _client.PostAsJsonAsync($"{LinksPath}/accounts/{mailboxId}", new { method = "Qr" });
        notLinkedDevice.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await notLinkedDevice.Content.ReadAsStringAsync()).ShouldBe("{\"kind\":\"NotLinkedDeviceAccount\"}");

        var stillLinked = await _client.PostAsJsonAsync($"{LinksPath}/accounts/{await SeedLinkedAccountAsync()}", new { method = "Qr" });
        stillLinked.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await stillLinked.Content.ReadAsStringAsync()).ShouldBe("{\"kind\":\"StillLinked\"}");
        _factory.HelperLauncher.Started.ShouldBeEmpty();
    }

    [Test]
    public async Task Every_route_needs_the_session_and_the_request_header()
    {
        using var anonymous = _factory.CreateGuardedClient();
        (await anonymous.PostAsJsonAsync(LinksPath, new { network = "WhatsApp", method = "Qr", notBusinessConfirmed = true })).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.GetAsync($"{LinksPath}/{Guid.NewGuid()}")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.PostAsync($"{LinksPath}/{Guid.NewGuid()}/cancel", null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.PostAsJsonAsync($"{LinksPath}/accounts/{Guid.NewGuid()}", new { method = "Qr" })).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        using var unguarded = await _factory.CreateSignedInClientAsync(guarded: false);
        (await unguarded.PostAsJsonAsync(LinksPath, new { network = "WhatsApp", method = "Qr", notBusinessConfirmed = true })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await unguarded.PostAsync($"{LinksPath}/{Guid.NewGuid()}/cancel", null)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await unguarded.PostAsJsonAsync($"{LinksPath}/accounts/{Guid.NewGuid()}", new { method = "Qr" })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        _factory.HelperLauncher.Started.ShouldBeEmpty();
    }

    private static async Task<Guid> SeedLinkedAccountAsync()
    {
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.WhatsApp, AuthKind = SourceAuthKind.LinkedDevice, DisplayName = "WhatsApp", UserName = "Owner (…42)",
            ProtectedSecret = "not-read-by-a-refused-relink", IsEnabled = true, ProcessingMode = SourceProcessingMode.NotifyOnly,
            ExternalUserId = LinkedDeviceTestData.SelfKey, CreatedUtc = DateTime.UtcNow,
        };
        await using var context = TestDatabase.CreateContext();
        await new SourceAccountRepository(context).AddLinkedDeviceAsync(account, CancellationToken.None);
        return account.Id;
    }

    private async Task<JsonElement> PollAsync(Guid linkId, string phase)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < deadline)
        {
            var root = JsonDocument.Parse(await _client.GetStringAsync($"{LinksPath}/{linkId}")).RootElement;
            if (root.GetProperty("phase").GetString() == phase)
            {
                return root;
            }

            await Task.Delay(20);
        }

        throw new TimeoutException($"The link did not reach {phase}.");
    }
}
