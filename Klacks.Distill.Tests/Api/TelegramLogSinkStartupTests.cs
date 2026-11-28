// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Telegram;
using Microsoft.Extensions.Logging;
using Shouldly;
using WTelegram;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The started API has replaced the Telegram library's process-wide console logger with Distill's sink (Amendment B item 6): a
/// library line reaches the application log only as the fixed line, never with its text, and a line below Error not at all.
/// </summary>
[TestFixture]
public class TelegramLogSinkStartupTests
{
    private const string LibraryText = "FLOOD_WAIT_X peer 4711 phone +41790000000 marker-5d0e";

    private Action<int, string> _original = null!;

    [SetUp]
    public void SetUp() => _original = Helpers.Log;

    [TearDown]
    public void TearDown() => Helpers.Log = _original;

    [Test]
    public void The_started_api_logs_a_library_error_only_as_the_fixed_line()
    {
        Helpers.Log = (_, _) => throw new InvalidOperationException("The default library logger is still installed.");
        using var factory = new DistillApiFactory();
        _ = factory.Services;
        factory.Logs.Clear();

        Helpers.Log((int)LogLevel.Information, LibraryText);
        Helpers.Log((int)LogLevel.Error, LibraryText);

        var entries = factory.Logs.Entries.Where(entry => entry.Category == TelegramLogSink.CategoryName).ToList();
        entries.Count.ShouldBe(1);
        entries[0].Template.ShouldBe(TelegramLogSink.ProblemTemplate);
        factory.Logs.AllText.ShouldAllBe(text => !text.Contains("marker-5d0e") && !text.Contains("+41790000000"));
    }
}
