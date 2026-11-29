// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.LinkedDevices;
using Klacks.Distill.Tests.LinkedDevices;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The session rows of the interruption table, each against the in-process fake, with the handler's calls and the fake's raw received
/// lines as the record of what happened.
/// </summary>
[TestFixture]
public class HelperSessionInterruptionTests
{
    private ManualTimeProvider _clock = null!;
    private RecordingIntakeHandler _handler = null!;
    private RecordingSessionObserver _observer = null!;
    private LogCapture _logs = null!;

    [SetUp]
    public void SetUp()
    {
        _clock = new ManualTimeProvider(new DateTimeOffset(2026, 11, 28, 8, 0, 0, TimeSpan.Zero));
        _handler = new RecordingIntakeHandler();
        _observer = new RecordingSessionObserver();
        _logs = new LogCapture();
    }

    [Test]
    public async Task A_helper_that_dies_before_its_line_stores_nothing_and_is_restarted()
    {
        var (fake, session) = await OpenAsync();

        fake.Exit();

        (await session.Completion.WaitAsync(TimeSpan.FromSeconds(10))).Kind.ShouldBe(HelperSessionEndKind.Exited);
        _handler.Messages.ShouldBeEmpty();
    }

    [Test]
    public async Task A_half_written_line_stores_nothing()
    {
        var (fake, session) = await OpenAsync();

        await fake.SendRawAsync(Encoding.UTF8.GetBytes(HelperSessionTests.Line(1, "A1")[..40]));
        fake.CloseStdout();

        (await session.Completion.WaitAsync(TimeSpan.FromSeconds(10))).Kind.ShouldBe(HelperSessionEndKind.Exited);
        _handler.Messages.ShouldBeEmpty();
        fake.ReceivedTypes.ShouldNotContain("ack");
    }

    [Test]
    public async Task A_line_whose_helper_died_is_stored_and_its_redelivery_is_acked_as_a_duplicate()
    {
        var (fake, session) = await OpenAsync();
        _handler.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        await fake.SendAsync(HelperSessionTests.Line(1, "A1"));
        await _handler.Entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        fake.Exit();
        _handler.Gate.SetResult();

        (await session.Completion.WaitAsync(TimeSpan.FromSeconds(10))).Kind.ShouldBe(HelperSessionEndKind.Exited);
        _handler.Messages.Count.ShouldBe(1);
        _logs.Messages.ShouldContain(message => message.Contains(HelperFaultCodes.AckUndelivered, StringComparison.Ordinal));

        var (again, secondSession) = await OpenAsync();
        _handler.Outcome = _ => LinkedDeviceIntakeOutcome.Duplicate;
        await again.SendAsync(HelperSessionTests.Line(1, "A1"));
        await again.WaitForTypeAsync("ack");
        again.Received.ShouldContain("{\"t\":\"ack\",\"seq\":1}");
        await secondSession.DisposeAsync();
    }

    [Test]
    public async Task Shutdown_finishes_the_line_in_flight_before_it_sends_shutdown()
    {
        var (fake, session) = await OpenAsync();
        _handler.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await fake.SendAsync(HelperSessionTests.Line(1, "A1"));
        await _handler.Entered.Task.WaitAsync(TimeSpan.FromSeconds(10));

        var stopping = session.ShutdownAsync();
        await Task.Delay(100);
        fake.ReceivedTypes.ShouldNotContain("shutdown");
        _handler.Gate.SetResult();
        await stopping.WaitAsync(TimeSpan.FromSeconds(10));

        fake.ReceivedTypes.ShouldBe(["start", "ack", "shutdown"]);
    }

    [Test]
    public async Task The_next_message_may_follow_its_ack_at_once_even_before_the_ack_write_returned()
    {
        var (fake, session) = await OpenAsync();
        fake.Process.BreakableStdin.DelayAfterFlush = TimeSpan.FromMilliseconds(200);
        fake.Respond = line => FakeHelper.TypeOf(line) == "ack" && line.Contains("\"seq\":1", StringComparison.Ordinal) ? [HelperSessionTests.Line(2, "A2")] : [];

        await fake.SendAsync(HelperSessionTests.Line(1, "A1"));
        await fake.WaitForCountAsync("ack", 2);

        _handler.Messages.Select(message => message.Seq).ShouldBe([1L, 2L]);
        session.Completion.IsCompleted.ShouldBeFalse();
        await session.DisposeAsync();
    }

    [Test]
    public async Task A_malformed_message_line_is_nacked_invalid_and_logged_by_field_and_code_only()
    {
        var (fake, session) = await OpenAsync();

        await fake.SendAsync(HelperSessionTests.Line(1, "A1").Replace("\"directMessage\"", "\"groupMessage\""));
        await fake.WaitForTypeAsync("nack");

        fake.Received.ShouldContain("{\"t\":\"nack\",\"seq\":1,\"reason\":\"invalid\"}");
        _handler.Messages.ShouldBeEmpty();
        _logs.Messages.ShouldContain(message => message.Contains(HelperFaultCodes.BadField, StringComparison.Ordinal) && message.Contains("context", StringComparison.Ordinal));
        _logs.AllText.ShouldNotContain(text => text.Contains(LinkedDeviceTestData.PreviewMarker, StringComparison.Ordinal) || text.Contains("Anna", StringComparison.Ordinal));
        session.Completion.IsCompleted.ShouldBeFalse();
        await session.DisposeAsync();
    }

    [TestCase("not json")]
    [TestCase("{\"t\":\"typing\"}")]
    [TestCase("{\"t\":\"message\",\"externalId\":\"x\"}")]
    [TestCase("{\"t\":\"hello\",\"contract\":\"1.0\",\"network\":\"whatsapp\",\"helperVersion\":\"x\",\"libraryVersion\":\"x\",\"builtUtc\":\"2026-11-28T08:00:00Z\"}")]
    public async Task An_unreadable_line_ends_the_helper(string line)
    {
        var (fake, session) = await OpenAsync();

        await fake.SendAsync(line);

        (await session.Completion.WaitAsync(TimeSpan.FromSeconds(10))).Kind.ShouldBe(HelperSessionEndKind.ProtocolFault);
        fake.Process.Disposed.ShouldBeTrue();
        _handler.Messages.ShouldBeEmpty();
    }

    [Test]
    public async Task An_oversized_line_ends_the_helper_and_stores_nothing()
    {
        var (fake, session) = await OpenAsync();

        await fake.SendRawAsync(Encoding.UTF8.GetBytes(new string('a', HelperContract.MaxLineBytes + 10)));

        (await session.Completion.WaitAsync(TimeSpan.FromSeconds(10))).ShouldBe(new HelperSessionEnd(HelperSessionEndKind.ProtocolFault, HelperFaultCodes.LineTooLong));
        _handler.Messages.ShouldBeEmpty();
    }

    [Test]
    public async Task A_second_message_before_the_ack_ends_the_helper()
    {
        var (fake, session) = await OpenAsync();
        _handler.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        await fake.SendAsync(HelperSessionTests.Line(1, "A1"));
        await _handler.Entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await fake.SendAsync(HelperSessionTests.Line(2, "A2"));

        (await session.Completion.WaitAsync(TimeSpan.FromSeconds(10))).ShouldBe(new HelperSessionEnd(HelperSessionEndKind.ProtocolFault, HelperFaultCodes.WindowExceeded));
        _handler.Gate.SetResult();
        _handler.Messages.Select(message => message.Seq).ShouldBe([1L]);
    }

    [Test]
    public async Task A_flood_of_heartbeats_keeps_memory_bounded_and_the_session_alive()
    {
        var (fake, session) = await OpenAsync();
        var beat = Encoding.UTF8.GetBytes("{\"t\":\"heartbeat\",\"connected\":true,\"lastServerTrafficUtc\":\"2026-11-28T08:00:30Z\"}\n");

        for (var index = 0; index < 5000; index++)
        {
            await fake.SendRawAsync(beat);
        }

        await fake.SendAsync(HelperSessionTests.Line(1, "A1"));
        await fake.WaitForTypeAsync("ack");
        session.Completion.IsCompleted.ShouldBeFalse();
        session.Connected.ShouldBeTrue();
        session.LastServerTrafficUtc.ShouldBe(new DateTime(2026, 11, 28, 8, 0, 30, DateTimeKind.Utc));
        await session.DisposeAsync();
    }

    [Test]
    public async Task A_broken_stdin_ends_the_session_and_kills_the_helper()
    {
        var (fake, session) = await OpenAsync();
        fake.Process.BreakableStdin.Break();

        await session.StatusAsync(CancellationToken.None);

        (await session.Completion.WaitAsync(TimeSpan.FromSeconds(10))).ShouldBe(new HelperSessionEnd(HelperSessionEndKind.Exited, HelperFaultCodes.StdinBroken));
        fake.Process.Disposed.ShouldBeTrue();
    }

    [Test]
    public async Task An_end_of_stdout_ends_the_session_as_an_exit()
    {
        var (fake, session) = await OpenAsync();

        fake.CloseStdout();

        (await session.Completion.WaitAsync(TimeSpan.FromSeconds(10))).Kind.ShouldBe(HelperSessionEndKind.Exited);
    }

    [Test]
    public async Task A_handler_that_throws_on_a_message_ends_the_session_as_a_fault_and_kills_the_helper_without_an_answer()
    {
        var (fake, session) = await OpenAsync();
        _handler.Outcome = _ => throw new InvalidOperationException(LinkedDeviceTestData.PreviewMarker);

        await fake.SendAsync(HelperSessionTests.Line(1, "A1"));

        (await session.Completion.WaitAsync(TimeSpan.FromSeconds(10)))
            .ShouldBe(new HelperSessionEnd(HelperSessionEndKind.Faulted, HelperFaultCodes.HandlerFailed));
        fake.Process.Disposed.ShouldBeTrue();
        fake.ReceivedTypes.ShouldBe(["start"]);
        _observer.Events.OfType<HelperSessionEnd>().Single().Kind.ShouldBe(HelperSessionEndKind.Faulted);
        AssertLoggedByTypeOnly();
    }

    [Test]
    public async Task A_handler_that_throws_on_revoked_ends_the_session_as_a_fault_and_kills_the_helper()
    {
        var (fake, session) = await OpenAsync();
        _handler.RevokedFailure = new InvalidOperationException(LinkedDeviceTestData.PreviewMarker);

        await fake.SendAsync("{\"t\":\"revoked\",\"externalId\":\"" + LinkedDeviceTestData.AnnaKey + ":A1\"}");

        (await session.Completion.WaitAsync(TimeSpan.FromSeconds(10)))
            .ShouldBe(new HelperSessionEnd(HelperSessionEndKind.Faulted, HelperFaultCodes.HandlerFailed));
        fake.Process.Disposed.ShouldBeTrue();
        _handler.Revoked.Count.ShouldBe(1);
        AssertLoggedByTypeOnly();
    }

    [Test]
    public async Task An_observer_that_throws_on_the_first_state_ends_the_session_as_a_fault_and_kills_the_helper()
    {
        _observer.StateFailure = new InvalidOperationException(LinkedDeviceTestData.PreviewMarker);
        var fake = new FakeHelper();
        var session = NewSession(fake);

        var opened = await session.OpenAsync(CancellationToken.None);

        opened.ShouldBe(new HelperSessionEnd(HelperSessionEndKind.Faulted, HelperFaultCodes.HandlerFailed));
        (await session.Completion.WaitAsync(TimeSpan.FromSeconds(10))).Kind.ShouldBe(HelperSessionEndKind.Faulted);
        fake.Process.Disposed.ShouldBeTrue();
        AssertLoggedByTypeOnly();
    }

    [Test]
    public async Task More_other_lines_than_the_cap_within_a_minute_end_the_helper_and_the_cap_counts_per_minute()
    {
        var (fake, session) = await OpenAsync();
        const string drained = "{\"t\":\"drained\",\"count\":0,\"completed\":true}";
        _clock.Advance(TimeSpan.FromMinutes(1));

        for (var line = 0; line < LinkedDeviceDefaults.MaxOtherLinesPerMinute; line++)
        {
            await fake.SendAsync(drained);
        }

        await fake.SendAsync(HelperSessionTests.Line(1, "A1"));
        await fake.WaitForCountAsync("ack", 1);
        _clock.Advance(TimeSpan.FromMinutes(1));
        for (var line = 0; line < LinkedDeviceDefaults.MaxOtherLinesPerMinute; line++)
        {
            await fake.SendAsync(drained);
        }

        await fake.SendAsync(HelperSessionTests.Line(2, "A2"));
        await fake.WaitForCountAsync("ack", 2);
        session.Completion.IsCompleted.ShouldBeFalse();

        await fake.SendAsync(drained);

        (await session.Completion.WaitAsync(TimeSpan.FromSeconds(10)))
            .ShouldBe(new HelperSessionEnd(HelperSessionEndKind.ProtocolFault, HelperFaultCodes.LineFlood));
        fake.Process.Disposed.ShouldBeTrue();
    }

    [Test]
    public async Task A_revoked_line_whose_handling_outlasts_the_intake_deadline_ends_the_session_as_a_fault()
    {
        var (fake, session) = await OpenAsync();
        _handler.RevokedHangs = true;

        await fake.SendAsync("{\"t\":\"revoked\",\"externalId\":\"" + LinkedDeviceTestData.AnnaKey + ":A1\"}");
        await _handler.RevokedEntered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        _clock.Advance(TimeSpan.FromSeconds(LinkedDeviceDefaults.IntakeDeadlineSeconds - 1));
        await Task.Delay(100);
        session.Completion.IsCompleted.ShouldBeFalse();
        _clock.Advance(TimeSpan.FromSeconds(1));

        (await session.Completion.WaitAsync(TimeSpan.FromSeconds(10)))
            .ShouldBe(new HelperSessionEnd(HelperSessionEndKind.Faulted, HelperFaultCodes.HandlerFailed));
        fake.Process.Disposed.ShouldBeTrue();
    }

    [Test]
    public async Task An_ack_that_cannot_be_written_within_its_limit_ends_the_session_as_stdin_broken()
    {
        var (fake, session) = await OpenAsync();
        fake.Process.BreakableStdin.Stuck = true;

        await fake.SendAsync(HelperSessionTests.Line(1, "A1"));
        await fake.Process.BreakableStdin.StuckEntered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        _clock.Advance(TimeSpan.FromSeconds(LinkedDeviceDefaults.StdinWriteTimeoutSeconds - 1));
        await Task.Delay(100);
        session.Completion.IsCompleted.ShouldBeFalse();
        _clock.Advance(TimeSpan.FromSeconds(1));

        (await session.Completion.WaitAsync(TimeSpan.FromSeconds(10)))
            .ShouldBe(new HelperSessionEnd(HelperSessionEndKind.Exited, HelperFaultCodes.StdinBroken));
        fake.Process.Disposed.ShouldBeTrue();
        _handler.Messages.Count.ShouldBe(1);
    }

    [Test]
    public async Task A_shutdown_that_cannot_be_written_within_its_limit_goes_on_to_terminate_and_kill()
    {
        var (fake, session) = await OpenAsync();
        fake.Process.BreakableStdin.Stuck = true;

        var stopping = session.ShutdownAsync();
        await fake.Process.BreakableStdin.StuckEntered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        _clock.Advance(TimeSpan.FromSeconds(LinkedDeviceDefaults.StdinWriteTimeoutSeconds));
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (!fake.Process.TerminateSignalled && DateTime.UtcNow < deadline)
        {
            await Task.Delay(10);
        }

        fake.Process.TerminateSignalled.ShouldBeTrue();
        _clock.Advance(TimeSpan.FromSeconds(LinkedDeviceDefaults.TerminateGraceSeconds));

        await stopping.WaitAsync(TimeSpan.FromSeconds(10));
        fake.Process.Disposed.ShouldBeTrue();
        (await session.Completion).Kind.ShouldBe(HelperSessionEndKind.Stopped);
        _logs.Messages.ShouldContain(message => message.Contains(HelperFaultCodes.StdinBroken, StringComparison.Ordinal));
    }

    private void AssertLoggedByTypeOnly()
    {
        _logs.Messages.ShouldContain(message => message.Contains(HelperFaultCodes.HandlerFailed, StringComparison.Ordinal)
            && message.Contains(nameof(InvalidOperationException), StringComparison.Ordinal));
        _logs.Exceptions.ShouldBeEmpty();
        _logs.AllText.ShouldNotContain(text => text.Contains(LinkedDeviceTestData.PreviewMarker, StringComparison.Ordinal));
    }

    private async Task<(FakeHelper Fake, HelperSession Session)> OpenAsync()
    {
        var fake = new FakeHelper();
        var session = NewSession(fake);
        (await session.OpenAsync(CancellationToken.None)).ShouldBeNull();
        return (fake, session);
    }

    private HelperSession NewSession(FakeHelper fake) => new(
        fake.Process,
        new HelperSessionStart(Guid.NewGuid(), HelperNetwork.WhatsApp, "/data/store.db", LinkedDeviceTestData.TestKey, LinkedDeviceTestData.TestKey, true),
        _handler, _observer, _clock, new CapturingLogger<HelperSession>(_logs));
}
