// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Infrastructure.LinkedDevices;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Tests.Infrastructure;
using Klacks.Distill.Tests.Integration;
using Klacks.Distill.Tests.LinkedDevices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// One linking conversation with a pairing code, a linked account, a delivered message, a connection test and a delete, through the
/// real application with the in-process fake: the phone number, the store key and the id key (as base64 and as hex of their bytes, read
/// from the fake's <c>start</c> line) appear in no response and no log line; the pairing code and the message text appear in no log line (they appear only in the answers meant to show them: the step and the note list).
/// </summary>
[TestFixture]
public class LinkedDeviceLeakApiTests
{
    private const string Phone = "+41790000042";
    private const string PairingCode = "PAIR-CODE-5e1c";

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
    }

    [TearDown]
    public async Task TearDown() => await TestDatabase.RemoveOwnerAsync();

    [Test]
    public async Task No_key_link_data_phone_number_or_message_text_reaches_a_log_or_a_response()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"distill-leak-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        var binary = Path.Combine(folder, "distill-wa");
        File.WriteAllBytes(binary, [1]);
        using var factory = new DistillApiFactory(services =>
        {
            services.PostConfigure<LinkedDeviceHelperOptions>(options =>
                options.WhatsApp = new HelperBinaryOptions { Path = binary, Sha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(binary))) });
            services.RemoveAll<IFileWriteAccessInspector>();
            services.AddSingleton<IFileWriteAccessInspector>(new PermissiveFileWriteAccessInspector());
        });
        factory.HelperLauncher.Create = _ =>
        {
            var helper = new FakeHelper();
            var respond = helper.Respond;
            helper.Respond = line => FakeHelper.TypeOf(line) switch
            {
                "start" => ["{\"t\":\"state\",\"state\":\"notLinked\"}"],
                "link" => ["{\"t\":\"linkStep\",\"display\":\"code\",\"data\":\"" + PairingCode + "\",\"expiresUtc\":\"2030-01-01T00:00:00Z\"}"],
                _ => respond(line),
            };
            return helper;
        };
        using var client = await factory.CreateSignedInClientAsync();
        var responses = new List<string>();

        var started = await client.PostAsJsonAsync("/api/linked-device-links", new { network = "WhatsApp", method = "Code", phone = Phone, notBusinessConfirmed = true });
        responses.Add(await started.Content.ReadAsStringAsync());
        var linkId = JsonDocument.Parse(responses[^1]).RootElement.GetProperty("linkId").GetGuid();
        var fake = factory.HelperLauncher.Last;
        await fake.WaitForTypeAsync("link");
        var start = JsonDocument.Parse(await fake.WaitForTypeAsync("start")).RootElement;
        var storeKey = start.GetProperty("storeKey").GetString()!;
        var idKey = start.GetProperty("idKey").GetString()!;
        await fake.SendAsync("{\"t\":\"linked\",\"self\":{\"key\":\"" + LinkedDeviceTestData.SelfKey + "\",\"name\":\"Owner\",\"phoneLast2\":\"42\"}}");
        await fake.WaitForTypeAsync("connect");
        await fake.SendAsync(HelperSessionTests.Line(1, "LEAK1"));
        await fake.WaitForTypeAsync("ack");
        responses.Add(await client.GetStringAsync($"/api/linked-device-links/{linkId}"));
        var accountId = JsonDocument.Parse(responses[^1]).RootElement.GetProperty("accountId").GetGuid();
        responses.Add(await client.GetStringAsync("/api/source-accounts"));
        responses.Add(await (await client.PostAsync($"/api/source-accounts/{accountId}/test", null)).Content.ReadAsStringAsync());
        responses.Add(await client.GetStringAsync("/api/linked-device-sessions"));
        responses.Add(await client.GetStringAsync("/api/linked-device-helpers"));
        var deleted = await client.DeleteAsync($"/api/source-accounts/{accountId}");
        responses.Add(string.Join("\n", deleted.Headers.Concat(deleted.Content.Headers).Select(header => header.Key + ":" + string.Join(",", header.Value))));

        deleted.Headers.GetValues(RemoteLogoutHeaders.HeaderName).Single().ShouldBe(RemoteLogoutHeaders.Done);
        fake.ReceivedTypes.ShouldContain("unlink");
        var leak = SecretLeakScan.FindLeak(
            [
                ("phone", Phone), ("phone digits", Phone[1..]),
                ("store key", storeKey), ("store key bytes", Convert.ToHexString(Convert.FromBase64String(storeKey))),
                ("id key", idKey), ("id key bytes", Convert.ToHexString(Convert.FromBase64String(idKey))),
            ],
            [("pairing code", PairingCode), ("preview", LinkedDeviceTestData.PreviewMarker), ("sender key", LinkedDeviceTestData.AnnaKey)],
            responses,
            factory.Logs.Entries);

        leak.ShouldBeNull();
        Directory.Delete(folder, recursive: true);
    }
}
