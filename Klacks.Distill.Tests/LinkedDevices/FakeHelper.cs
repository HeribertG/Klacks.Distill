// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;

namespace Klacks.Distill.Tests.LinkedDevices;

/// <summary>
/// An in-process helper for unit and integration tests. It records every line Distill wrote, raw and in order, duplicates kept
/// (<see cref="Received"/>), answers through <see cref="Respond"/> (the default answers like a well-behaved idle helper), and lets the
/// test write any bytes to Distill (<see cref="SendAsync"/>, <see cref="SendRawAsync"/>), close stdout half-way, or exit. A line
/// Distill writes after the fake exited throws, like a broken pipe.
/// </summary>
internal sealed class FakeHelper
{
    internal const string DefaultHello =
        "{\"t\":\"hello\",\"contract\":\"1.0\",\"network\":\"whatsapp\",\"helperVersion\":\"0.0.0-fake\",\"libraryVersion\":\"fake\",\"builtUtc\":\"2026-11-28T08:00:00Z\"}";

    internal static readonly string IdleState =
        "{\"t\":\"state\",\"state\":\"idle\",\"self\":{\"key\":\"" + LinkedDeviceTestData.SelfKey + "\",\"name\":\"Owner\",\"phoneLast2\":\"42\"}}";

    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(10);

    private readonly Lock _gate = new();
    private readonly List<string> _received = [];
    private readonly SemaphoreSlim _arrived = new(0);

    internal FakeHelper(string? hello = DefaultHello)
    {
        Process = new FakeHelperProcess();
        Respond = DefaultRespond;
        _ = Task.Run(ReadStdinAsync);
        if (hello is not null)
        {
            _ = SendAsync(hello);
        }
    }

    internal FakeHelperProcess Process { get; }

    internal Func<string, IEnumerable<string>> Respond { get; set; }

    internal bool ExitOnShutdown { get; set; } = true;

    internal bool ExitOnUnlink { get; set; } = true;

    internal IReadOnlyList<string> Received
    {
        get
        {
            lock (_gate)
            {
                return [.. _received];
            }
        }
    }

    internal IReadOnlyList<string> ReceivedTypes => Received.Select(TypeOf).ToList();

    internal async Task SendAsync(string line) => await SendRawAsync(Encoding.UTF8.GetBytes(line + "\n"));

    internal async Task SendRawAsync(byte[] bytes)
    {
        await Process.StdoutPipe.Writer.WriteAsync(bytes);
        await Process.StdoutPipe.Writer.FlushAsync();
    }

    internal async Task SendStderrAsync(string line)
    {
        await Process.StderrPipe.Writer.WriteAsync(Encoding.UTF8.GetBytes(line + "\n"));
        await Process.StderrPipe.Writer.FlushAsync();
    }

    internal void CloseStdout() => Process.StdoutPipe.Writer.Complete();

    internal void Exit() => Process.MarkExited();

    internal async Task<string> WaitForTypeAsync(string type)
    {
        var deadline = DateTime.UtcNow + WaitLimit;
        while (DateTime.UtcNow < deadline)
        {
            var found = Received.FirstOrDefault(line => TypeOf(line) == type);
            if (found is not null)
            {
                return found;
            }

            await _arrived.WaitAsync(TimeSpan.FromMilliseconds(50));
        }

        throw new TimeoutException($"Distill did not write a '{type}' line in time.");
    }

    internal async Task WaitForCountAsync(string type, int count)
    {
        var deadline = DateTime.UtcNow + WaitLimit;
        while (DateTime.UtcNow < deadline)
        {
            if (Received.Count(line => TypeOf(line) == type) >= count)
            {
                return;
            }

            await _arrived.WaitAsync(TimeSpan.FromMilliseconds(50));
        }

        throw new TimeoutException($"Distill did not write {count} '{type}' lines in time.");
    }

    internal static string TypeOf(string line) => JsonDocument.Parse(line).RootElement.GetProperty("t").GetString()!;

    private IEnumerable<string> DefaultRespond(string line) => TypeOf(line) switch
    {
        "start" or "status" => [IdleState],
        "connect" when line.Contains("\"drain\"", StringComparison.Ordinal) => ["{\"t\":\"drained\",\"count\":0,\"completed\":true}"],
        "connect" => ["{\"t\":\"state\",\"state\":\"connected\"}"],
        "disconnect" => ["{\"t\":\"state\",\"state\":\"idle\"}"],
        "unlink" => ["{\"t\":\"unlinked\",\"confirmed\":true}", "{\"t\":\"bye\"}"],
        "shutdown" => ["{\"t\":\"bye\"}"],
        _ => [],
    };

    private async Task ReadStdinAsync()
    {
        var reader = Process.StdinPipe.Reader;
        var pending = new StringBuilder();
        while (true)
        {
            var result = await reader.ReadAsync();
            foreach (var segment in result.Buffer)
            {
                pending.Append(Encoding.UTF8.GetString(segment.Span));
            }

            reader.AdvanceTo(result.Buffer.End);
            var text = pending.ToString();
            var end = text.LastIndexOf('\n');
            if (end >= 0)
            {
                pending.Clear().Append(text[(end + 1)..]);
                foreach (var line in text[..end].Split('\n'))
                {
                    lock (_gate)
                    {
                        _received.Add(line);
                    }

                    _arrived.Release();
                    foreach (var answer in Respond(line))
                    {
                        await SendAsync(answer);
                    }

                    var type = TypeOf(line);
                    if ((type == "shutdown" && ExitOnShutdown) || (type == "unlink" && ExitOnUnlink))
                    {
                        Exit();
                    }
                }
            }

            if (result.IsCompleted)
            {
                Exit();
                return;
            }
        }
    }
}
