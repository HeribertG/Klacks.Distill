// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text.Json;
using Klacks.Distill.Tests.Architecture;

namespace Klacks.Distill.Tests.LinkedDevices;

/// <summary>
/// Locates the built fake helper executable (same configuration as the tests), writes a scenario into a working folder, and reads back
/// what the executable recorded there. Its SHA-256 is what a test configures as the expected hash.
/// </summary>
internal static class FakeHelperExecutable
{
    internal const string ScenarioFile = "fake-helper-scenario.json";
    internal const string ReceivedFile = "fake-helper-received.jsonl";
    internal const string LaunchFile = "fake-helper-launch.json";

    private const string ProjectFolder = "Klacks.Distill.FakeHelper";
    private const string BinFolder = "bin";
    private const string ExecutableName = "Klacks.Distill.FakeHelper";
    private const string WindowsExtension = ".exe";

    internal static string Path
    {
        get
        {
            var testDirectory = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            var framework = testDirectory.Name;
            var configuration = testDirectory.Parent!.Name;
            var root = System.IO.Path.GetDirectoryName(RepositoryPaths.ApiRoot())!;
            var name = OperatingSystem.IsWindows() ? ExecutableName + WindowsExtension : ExecutableName;
            return System.IO.Path.Combine(root, ProjectFolder, BinFolder, configuration, framework, name);
        }
    }

    internal static string Sha256Hex => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path)));

    internal static void WriteScenario(string folder, string mode, string network = "whatsapp", IReadOnlyList<string>? messages = null) =>
        File.WriteAllText(System.IO.Path.Combine(folder, ScenarioFile), JsonSerializer.Serialize(new
        {
            Mode = mode, Network = network, SelfKey = LinkedDeviceTestData.SelfKey, Messages = messages ?? [],
        }));

    internal static IReadOnlyList<string> Received(string folder)
    {
        var path = System.IO.Path.Combine(folder, ReceivedFile);
        return File.Exists(path) ? File.ReadAllLines(path) : [];
    }

    internal static JsonDocument Launch(string folder) => JsonDocument.Parse(File.ReadAllText(System.IO.Path.Combine(folder, LaunchFile)));
}
