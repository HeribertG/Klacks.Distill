// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;

namespace Klacks.Distill.FakeHelper;

/// <summary>
/// A test executable that speaks the helper contract without any network: it writes <c>hello</c>, answers <c>start</c>, <c>status</c>,
/// <c>connect</c>, <c>disconnect</c>, <c>unlink</c> and <c>shutdown</c>, delivers the scenario's messages in a drain one at a time,
/// and exits when stdin ends (unless the scenario's mode says otherwise). It records, in its working directory, every line it
/// received (<see cref="ReceivedFile"/>, raw, in order, duplicates kept) and how it was launched (<see cref="LaunchFile"/>: the
/// argument count and every environment variable), so tests can scan the whole conversation and the launch for secrets.
/// </summary>
internal static class FakeHelperProgram
{
    internal const string ReceivedFile = "fake-helper-received.jsonl";
    internal const string LaunchFile = "fake-helper-launch.json";

    private const int AckWaitSeconds = 30;
    private const int CrashExitCode = 3;
    private const string NewLine = "\n";

    internal static async Task<int> RunAsync()
    {
        var directory = Environment.CurrentDirectory;
        var scenarioPath = Path.Combine(directory, FakeHelperScenario.FileName);
        var scenario = File.Exists(scenarioPath)
            ? JsonSerializer.Deserialize<FakeHelperScenario>(await File.ReadAllTextAsync(scenarioPath)) ?? new FakeHelperScenario()
            : new FakeHelperScenario();
        await File.WriteAllTextAsync(Path.Combine(directory, LaunchFile), JsonSerializer.Serialize(new
        {
            ArgumentCount = Environment.GetCommandLineArgs().Length - 1,
            Environment = Environment.GetEnvironmentVariables().Keys.Cast<object>().ToDictionary(
                key => key.ToString()!, key => Environment.GetEnvironmentVariable(key.ToString()!)),
        }));

        using var stdin = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false));
        await using var stdout = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true, NewLine = NewLine };
        await using var stderr = new StreamWriter(Console.OpenStandardError(), new UTF8Encoding(false)) { AutoFlush = true, NewLine = NewLine };
        await using var received = new StreamWriter(Path.Combine(directory, ReceivedFile), append: true, new UTF8Encoding(false)) { AutoFlush = true, NewLine = NewLine };

        if (scenario.Mode == FakeHelperScenario.ModeSilent)
        {
            while (await stdin.ReadLineAsync() is not null)
            {
            }

            return 0;
        }

        await stdout.WriteLineAsync("{\"t\":\"hello\",\"contract\":\"1.0\",\"network\":\"" + scenario.Network
            + "\",\"helperVersion\":\"0.0.0-fake\",\"libraryVersion\":\"fake\",\"builtUtc\":\"2026-11-28T08:00:00Z\"}");
        await stderr.WriteLineAsync("{\"level\":\"info\",\"code\":\"started\"}");
        if (scenario.Mode == FakeHelperScenario.ModeCrashAfterHello)
        {
            return CrashExitCode;
        }

        var self = "\"self\":{\"key\":\"" + scenario.SelfKey + "\",\"name\":\"Owner\",\"phoneLast2\":\"42\"}";
        while (true)
        {
            var line = await stdin.ReadLineAsync();
            if (line is null)
            {
                if (scenario.Mode == FakeHelperScenario.ModeIgnoreEof)
                {
                    await Task.Delay(Timeout.Infinite);
                }

                return 0;
            }

            await received.WriteLineAsync(line);
            string? type;
            using (var command = JsonDocument.Parse(line))
            {
                type = command.RootElement.GetProperty("t").GetString();
            }

            switch (type)
            {
                case "start":
                case "status":
                    await stdout.WriteLineAsync("{\"t\":\"state\",\"state\":\"idle\"," + self + "}");
                    break;
                case "connect" when line.Contains("\"drain\"", StringComparison.Ordinal):
                    var count = 0;
                    foreach (var message in scenario.Messages)
                    {
                        await stdout.WriteLineAsync(message);
                        using var wait = new CancellationTokenSource(TimeSpan.FromSeconds(AckWaitSeconds));
                        var answer = await stdin.ReadLineAsync(wait.Token);
                        if (answer is null)
                        {
                            return 0;
                        }

                        await received.WriteLineAsync(answer);
                        count++;
                    }

                    await stdout.WriteLineAsync("{\"t\":\"drained\",\"count\":" + count + ",\"completed\":true}");
                    break;
                case "connect":
                    await stdout.WriteLineAsync("{\"t\":\"state\",\"state\":\"connected\"}");
                    break;
                case "disconnect":
                    await stdout.WriteLineAsync("{\"t\":\"state\",\"state\":\"idle\"}");
                    break;
                case "unlink":
                    await stdout.WriteLineAsync("{\"t\":\"unlinked\",\"confirmed\":true}");
                    await stdout.WriteLineAsync("{\"t\":\"bye\"}");
                    return 0;
                case "shutdown":
                    await stdout.WriteLineAsync("{\"t\":\"bye\"}");
                    return 0;
                case "ack":
                case "nack":
                case "configure":
                    break;
                default:
                    await stdout.WriteLineAsync("{\"t\":\"error\",\"code\":\"unknownCommand\"}");
                    break;
            }
        }
    }
}
