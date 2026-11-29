// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Klacks.Distill.Tests.Infrastructure;
using Klacks.Distill.Tests.LinkedDevices;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The supervisor's and the intake's log lines over a conversation that uses every path (stored, duplicate, refused, malformed,
/// forbidden preview, revoked, stderr text, a protocol fault) never contain a key (store key, id key), a name, a label, a preview,
/// a sender key or what a helper wrote to stderr (a name, a phone number); neither do logged exceptions nor the supervisor's
/// snapshot in its string form. The C3e path carries no full phone number (a helper reports only the last two digits); the stderr
/// line stands in for a helper that writes one anyway.
/// </summary>
[TestFixture]
public class LinkedDeviceSupervisorLeakTests
{
    private const string PhoneNumber = "+41790000042";

    [SetUp]
    public async Task SetUp() => await TestDatabase.ResetAsync();

    [Test]
    public async Task No_key_name_label_or_text_reaches_a_log_line()
    {
        await using var harness = new SupervisorHarness();
        var (account, _, storeKey) = await harness.SeedAsync();
        await harness.TickAsync();
        var fake = harness.Fakes.Last;
        await fake.WaitForTypeAsync("connect");
        var idKey = JsonDocument.Parse(await fake.WaitForTypeAsync("start")).RootElement.GetProperty("idKey").GetString()!;

        await fake.SendAsync(HelperSessionTests.Line(1, "K1"));
        await fake.WaitForCountAsync("ack", 1);
        await fake.SendAsync(HelperSessionTests.Line(2, "K1"));
        await fake.WaitForCountAsync("ack", 2);
        await fake.SendAsync(HelperSessionTests.Line(3, "K3").Replace("\"fromMe\":false", "\"fromMe\":true"));
        await fake.WaitForCountAsync("nack", 1);
        await fake.SendAsync(HelperSessionTests.Line(4, "K4").Replace("\"directMessage\"", "\"groupMessage\""));
        await fake.WaitForCountAsync("nack", 2);
        await fake.SendAsync(HelperSessionTests.Line(5, "K5").Replace("\"disappearing\":false", "\"disappearing\":true"));
        await fake.WaitForCountAsync("ack", 3);
        await fake.SendAsync("{\"t\":\"revoked\",\"externalId\":\"" + LinkedDeviceTestData.AnnaKey + ":K1\"}");
        await fake.SendStderrAsync("{\"level\":\"error\",\"code\":\"" + LinkedDeviceTestData.AnnaName + "\"}");
        await fake.SendStderrAsync("{\"level\":\"error\",\"code\":\"started\",\"phone\":\"" + PhoneNumber + "\"}");
        await fake.SendStderrAsync("pairing for " + PhoneNumber);
        var snapshotWhileRunning = string.Join(";", harness.Supervisor.Snapshot());
        await fake.SendAsync("{\"t\":\"state\",\"state\":\"" + LinkedDeviceTestData.PreviewMarker + "\"}");
        await harness.Supervisor.WhenSessionEndedAsync(account);

        var secrets = new[]
        {
            Convert.ToBase64String(storeKey), idKey, LinkedDeviceTestData.PreviewMarker, LinkedDeviceTestData.AnnaKey,
            LinkedDeviceTestData.AnnaName, LinkedDeviceTestData.SelfKey, "Anna", PhoneNumber,
        };
        harness.Logs.AllText.Where(text => secrets.Any(secret => text.Contains(secret, StringComparison.Ordinal))).ShouldBeEmpty();
        harness.Logs.Messages.Count.ShouldBeGreaterThan(5);
        var snapshots = snapshotWhileRunning + string.Join(";", harness.Supervisor.Snapshot());
        snapshots.ShouldContain(account.ToString());
        secrets.Where(secret => snapshots.Contains(secret, StringComparison.Ordinal)).ShouldBeEmpty();
    }
}
