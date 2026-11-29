// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.LinkedDevices;
using Klacks.Distill.Tests.Infrastructure;
using Klacks.Distill.Tests.LinkedDevices;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The same end to end with the REAL launcher, the REAL binary verifier (hash of the built fake executable) and the real fake
/// executable as a child process on the current operating system. The executable records its whole conversation and its launch, so
/// the test proves invariant I5: the keys appear only in the start line, never in the arguments, the environment, stderr, the logs.
/// After the stop the child process is gone.
/// </summary>
[TestFixture]
public class LinkedDeviceRealProcessEndToEndTests
{
    private static readonly TimeSpan DeliveryLimit = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan DeliveryPoll = TimeSpan.FromMilliseconds(100);

    [SetUp]
    public async Task SetUp() => await TestDatabase.ResetAsync();

    [Test]
    public async Task The_keys_appear_only_in_the_start_line_and_never_in_argv_environment_stderr_logs_or_responses()
    {
        var real = OperatingSystem.IsWindows() ? (IFileWriteAccessInspector)new WindowsFileWriteAccessInspector() : new UnixFileWriteAccessInspector();
        var launcher = new RecordingProcessLauncher(new HelperProcessLauncher());
        await using var harness = new SupervisorHarness(launcher, new TestBuildOutputWriteAccessInspector(real), FakeHelperExecutable.Path);
        harness.Environment = FakeHelperEnvironment.Allowed;
        var (account, link, storeKey) = await harness.SeedAsync();
        var folder = Path.GetDirectoryName(harness.Folders.StorePathOf(account, link))!;
        FakeHelperExecutable.WriteScenario(folder, "normal", messages: [HelperSessionTests.Line(1, "P1"), HelperSessionTests.Line(2, "P2")]);

        await harness.TickAsync();
        await WaitForAsync(async () => (await IntakeHarness.CountAsync()).Notes == 2);
        await harness.Supervisor.StopAsync(CancellationToken.None);

        launcher.ProcessIds.Count.ShouldBe(1);
        launcher.AnyAlive.ShouldBeFalse();
        var received = FakeHelperExecutable.Received(folder);
        var storeKeyText = Convert.ToBase64String(storeKey);
        received.Count(line => line.Contains(storeKeyText, StringComparison.Ordinal)).ShouldBe(1);
        received.Single(line => line.Contains(storeKeyText, StringComparison.Ordinal)).ShouldStartWith("{\"t\":\"start\"");
        received.Count(line => line.StartsWith("{\"t\":\"ack\"", StringComparison.Ordinal)).ShouldBe(2);
        using var launch = FakeHelperExecutable.Launch(folder);
        launch.RootElement.GetProperty("ArgumentCount").GetInt32().ShouldBe(0);
        launch.RootElement.GetProperty("Environment").GetRawText().ShouldNotContain(storeKeyText);
        var secrets = new[] { storeKeyText, LinkedDeviceTestData.PreviewMarker, LinkedDeviceTestData.AnnaKey, "Anna" };
        harness.Logs.AllText.Where(text => secrets.Any(secret => text.Contains(secret, StringComparison.Ordinal))).ShouldBeEmpty();
        harness.Logs.Messages.ShouldContain(message => message.Contains("reported started", StringComparison.Ordinal));
    }

    private static async Task WaitForAsync(Func<Task<bool>> condition)
    {
        var deadline = DateTime.UtcNow + DeliveryLimit;
        while (DateTime.UtcNow < deadline)
        {
            if (await condition())
            {
                return;
            }

            await Task.Delay(DeliveryPoll);
        }

        throw new TimeoutException("The real fake helper did not deliver in time.");
    }
}
