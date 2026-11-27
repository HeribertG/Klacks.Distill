// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class LogCaptureConcurrencyTests
{
    private const int Writers = 8;
    private const int EntriesPerWriter = 4000;
    private const string Message = "line";

    [Test]
    public async Task Entries_written_from_many_threads_are_all_kept_while_another_thread_reads()
    {
        var capture = new LogCapture();
        using var stop = new CancellationTokenSource();
        var failures = new List<Exception>();

        var reader = Task.Run(() =>
        {
            while (!stop.IsCancellationRequested)
            {
                try
                {
                    _ = string.Join("\n", capture.AllText).Length;
                }
                catch (Exception exception)
                {
                    lock (failures)
                    {
                        failures.Add(exception);
                    }
                }
            }
        });

        var writers = Enumerable.Range(0, Writers).Select(_ => Task.Run(() =>
        {
            var logger = new CapturingLogger<object>(capture);
            for (var entry = 0; entry < EntriesPerWriter; entry++)
            {
                logger.Log(Microsoft.Extensions.Logging.LogLevel.Error, default, Message, new InvalidOperationException(), (state, _) => state);
            }
        })).ToArray();

        await Task.WhenAll(writers);
        await stop.CancelAsync();
        await reader;

        failures.ShouldBeEmpty();
        capture.Messages.Count.ShouldBe(Writers * EntriesPerWriter);
        capture.Exceptions.Count.ShouldBe(Writers * EntriesPerWriter);
        capture.ErrorCount.ShouldBe(Writers * EntriesPerWriter);
        capture.Messages.ShouldAllBe(message => message == Message);
    }
}
