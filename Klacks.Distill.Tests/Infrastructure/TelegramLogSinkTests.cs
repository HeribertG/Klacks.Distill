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
/// Error or worse becomes one fixed line with the level only; only the library's exact line of a Telegram error answer passes its code
/// and its upper-case name as fields, every other shape (exception dumps, socket texts, digits, hashes, new lines) stays level-only; and
/// constructing a client after the sink is installed writes nothing.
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
    public void The_library_line_of_a_telegram_error_answer_passes_its_code_and_name_only()
    {
        var capture = new LogCapture();
        TelegramLogSink.Install(new CapturingLoggerProvider(capture).CreateLogger(TelegramLogSink.CategoryName));

        Helpers.Log((int)LogLevel.Error, "             → RpcError 401 AUTH_KEY_UNREGISTERED        #1A2B");

        capture.Entries.Single().Template.ShouldBe(TelegramLogSink.ErrorAnswerTemplate);
        capture.Messages.Single().ShouldContain("401");
        capture.Messages.Single().ShouldContain("AUTH_KEY_UNREGISTERED");
        capture.Messages.Single().ShouldNotContain("1A2B");
    }

    [TestCase("             → RpcError 400 PHONE_NUMBER_INVALID +41790000000 #1A2B")]
    [TestCase("             → RpcError 400 phone_code_hash_marker_3a7c       #1A2B")]
    [TestCase("             → RpcError 400 PHONE_CODE_INVALID        #1A2B\n+41790000000")]
    [TestCase("             → RpcError 400 PHONE_CODE_INVALID        #1A2B\n")]
    [TestCase("While deserializing frame #1cb5c415: System.Exception: +41790000000 marker-3a7c\n   at WTelegram.Client.Reader()")]
    [TestCase("SocketException ConnectionRefused (10061): No connection could be made to 149.154.167.50:443")]
    [TestCase("Error while fetching current user! (AUTH_KEY_UNREGISTERED 41790000000)")]
    [TestCase("RpcError 400 PHONE_NUMBER_INVALID")]
    public void Any_other_shape_of_an_error_line_is_logged_with_its_level_only(string text)
    {
        var capture = new LogCapture();
        TelegramLogSink.Install(new CapturingLoggerProvider(capture).CreateLogger(TelegramLogSink.CategoryName));

        Helpers.Log((int)LogLevel.Error, text);

        capture.Entries.Single().Template.ShouldBe(TelegramLogSink.ProblemTemplate);
        capture.AllText.ShouldAllBe(line =>
            !line.Contains("41790000000") && !line.Contains("marker") && !line.Contains("149.154") && !line.Contains("PHONE") && !line.Contains("AUTH_KEY"));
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
