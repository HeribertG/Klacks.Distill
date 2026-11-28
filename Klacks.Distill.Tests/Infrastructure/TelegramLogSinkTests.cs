// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Telegram;
using Klacks.Distill.Tests.Telegram;
using Microsoft.Extensions.Logging;
using Shouldly;
using WTelegram;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The library's own log never reaches Distill's log with its text (design 5.3, Amendment B item 6): lines below Error are dropped, an
/// Error or worse becomes one fixed line with the level only, and constructing a client after the sink is installed writes nothing.
/// </summary>
[TestFixture]
public class TelegramLogSinkTests
{
    private const string LibraryText = "peer 4711 phone +41790000000 payload marker-3a7c";

    private Action<int, string> _original = null!;

    [SetUp]
    public void SetUp() => _original = Helpers.Log;

    [TearDown]
    public void TearDown() => Helpers.Log = _original;

    [Test]
    public void Only_errors_are_logged_and_never_with_the_library_text()
    {
        var capture = new LogCapture();
        TelegramLogSink.Install(new CapturingLoggerProvider(capture).CreateLogger(TelegramLogSink.CategoryName));

        foreach (var level in Enum.GetValues<LogLevel>().Where(level => level != LogLevel.None))
        {
            Helpers.Log((int)level, LibraryText);
        }

        capture.Entries.Count.ShouldBe(2);
        capture.Entries.ShouldAllBe(entry => entry.Template == TelegramLogSink.ProblemTemplate);
        capture.AllText.ShouldAllBe(text => !text.Contains("marker-3a7c") && !text.Contains("+41790000000") && !text.Contains("4711"));
    }

    [Test]
    public void Constructing_and_disposing_a_client_after_the_sink_is_installed_writes_nothing()
    {
        var capture = new LogCapture();
        TelegramLogSink.Install(new CapturingLoggerProvider(capture).CreateLogger(TelegramLogSink.CategoryName));

        using (var client = new ScriptedTelegramClient(new TelegramScript(), TelegramConnectionPurpose.Pass))
        {
            client.ShouldNotBeNull();
        }

        capture.Entries.ShouldBeEmpty();
    }
}
