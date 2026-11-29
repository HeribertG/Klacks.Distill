// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Runtime.Versioning;
using Klacks.Distill.Api.Infrastructure.LinkedDevices;
using Klacks.Distill.Tests.LinkedDevices;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The real launcher with the real fake executable on the current operating system: no argument and only the allow-listed
/// environment reach the child; the child exits when its stdin closes; on Windows, closing the Job Object kills a child that ignores
/// stdin. Windows itself sets <c>PROCESSOR_ARCHITECTURE</c> in every new process (it overwrites a value the parent passes), so that
/// one name is not a leak of the parent's environment.
/// </summary>
[TestFixture]
public class HelperProcessLauncherTests
{
    private const int ExitWaitSeconds = 10;
    private const string WindowsSetsItselfVariable = "PROCESSOR_ARCHITECTURE";
    private const int DeleteAttempts = 50;
    private const int DeleteRetryMilliseconds = 100;

    private string _folder = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = Path.Combine(Path.GetTempPath(), $"distill-launch-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_folder);
    }

    [TearDown]
    public async Task TearDown()
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                Directory.Delete(_folder, recursive: true);
                return;
            }
            catch (IOException) when (attempt < DeleteAttempts)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(DeleteRetryMilliseconds));
            }
        }
    }

    [Test]
    public async Task No_argument_and_only_the_allow_listed_environment_reach_the_child()
    {
        FakeHelperExecutable.WriteScenario(_folder, "normal");
        await using var process = new HelperProcessLauncher().Start(new HelperLaunchRequest(
            FakeHelperExecutable.Path, _folder, FakeHelperEnvironment.Allowed()));
        await ReadHelloAsync(process);
        process.StandardInput.Close();
        await process.WaitForExitAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(ExitWaitSeconds));

        using var launch = FakeHelperExecutable.Launch(_folder);
        launch.RootElement.GetProperty("ArgumentCount").GetInt32().ShouldBe(0);
        var names = launch.RootElement.GetProperty("Environment").EnumerateObject().Select(variable => variable.Name).ToList();
        var allowed = new HashSet<string>(["SystemRoot", "windir", WindowsSetsItselfVariable], StringComparer.OrdinalIgnoreCase);
        names.Where(name => !allowed.Contains(name) && !IsRuntimeVariable(name)).ShouldBeEmpty();
    }

    [Test]
    public async Task A_child_exits_when_its_stdin_closes()
    {
        FakeHelperExecutable.WriteScenario(_folder, "normal");
        await using var process = new HelperProcessLauncher().Start(new HelperLaunchRequest(
            FakeHelperExecutable.Path, _folder, FakeHelperEnvironment.Allowed()));
        await ReadHelloAsync(process);

        process.StandardInput.Close();

        await process.WaitForExitAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(ExitWaitSeconds));
        process.HasExited.ShouldBeTrue();
    }

    [Test]
    [Platform(Include = "Win")]
    [SupportedOSPlatform("windows")]
    public async Task Closing_the_job_object_kills_a_child_that_ignores_stdin()
    {
        FakeHelperExecutable.WriteScenario(_folder, "ignoreEof");
        var process = new HelperProcessLauncher().Start(new HelperLaunchRequest(
            FakeHelperExecutable.Path, _folder, FakeHelperEnvironment.Allowed()));
        await ReadHelloAsync(process);
        using var watcher = Process.GetProcessById(process.ProcessId);
        process.StandardInput.Close();
        await Task.Delay(TimeSpan.FromSeconds(1));
        watcher.HasExited.ShouldBeFalse();

        ((SystemHelperProcess)process).CloseJobObjectOnly();

        await watcher.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(ExitWaitSeconds));
        watcher.HasExited.ShouldBeTrue();
        await process.DisposeAsync();
    }

    private static async Task ReadHelloAsync(IHelperProcess process)
    {
        var reader = new HelperLineReader(process.StandardOutput);
        var read = await reader.ReadLineAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(ExitWaitSeconds));
        read.Text.ShouldNotBeNull();
        read.Text.ShouldContain("\"t\":\"hello\"");
    }

    private static bool IsRuntimeVariable(string name) =>
        name.StartsWith("DOTNET_", StringComparison.OrdinalIgnoreCase) || name.StartsWith("COMPlus_", StringComparison.OrdinalIgnoreCase);
}
