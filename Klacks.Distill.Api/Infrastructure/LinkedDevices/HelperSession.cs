// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Threading.Channels;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// One running helper process and its conversation (contract sections 1–5, interruption table X1–X26). A reader task reads stdout
/// continuously (design 4.6): it stamps heartbeats at once, completes an awaited answer (<c>state</c>, <c>drained</c>,
/// <c>unlinked</c>) at once, counts unanswered messages (window 1: a second one is the fault <c>windowExceeded</c>) and queues every
/// line but a heartbeat in a channel of <see cref="LinkedDeviceDefaults.MaxQueuedLines"/> (when it is full the reader waits, which
/// pushes back on the helper, never on Distill's memory). The loop handles the queued lines in order: a message goes to the
/// <see cref="IHelperLineHandler"/> and gets <c>ack</c> for Stored, Duplicate, DroppedByRule and TooOld and <c>nack</c> otherwise; the
/// window opens again when the handler has decided, before the answer is written, and the line counts as finished once the answer is
/// written (an answer that cannot be written is logged as <c>ackUndelivered</c> and ends the session with <c>stdinBroken</c>). A
/// message whose sequence number cannot be read, any unreadable or unknown line, a line over the limit, a second <c>hello</c>, and more
/// than <see cref="LinkedDeviceDefaults.MaxOtherLinesPerMinute"/> queued lines other than <c>message</c> within a minute
/// (<c>lineFlood</c>; heartbeats are not queued and not counted) end the session as a protocol fault (the process is killed). A queued
/// line whose handling throws (Distill's own storage or observer failed, or a <c>revoked</c> not handled within
/// <see cref="LinkedDeviceDefaults.IntakeDeadlineSeconds"/>) ends the session as <see cref="HelperSessionEndKind.Faulted"/> with
/// <c>handlerFailed</c>, logged by the exception's type only; the line gets no answer, so the helper delivers it again after the
/// restart, and the process is killed. <see cref="OpenAsync"/> waits for <c>hello</c> (<see cref="LinkedDeviceDefaults.HelloTimeoutSeconds"/>), refuses
/// another network or major (it sends <c>shutdown</c>, never <c>start</c>), writes <c>start</c> and waits for the first <c>state</c>
/// (<see cref="LinkedDeviceDefaults.StartAnswerTimeoutSeconds"/>); an observer that throws on that first state ends the session the
/// same way (<c>handlerFailed</c>). Requests (<see cref="StatusAsync"/>, <see cref="DrainAsync"/>,
/// <see cref="UnlinkAsync"/>) run one at a time and give null when no answer came in time; an unlink does not queue behind a running
/// request: that request (and one that starts while the unlink waits) stops waiting for its answer and gives null. <see cref="ShutdownAsync"/> waits for the
/// message in flight (at most <see cref="LinkedDeviceDefaults.IntakeDeadlineSeconds"/>), writes <c>shutdown</c>, waits
/// <see cref="LinkedDeviceDefaults.ShutdownGraceSeconds"/> (not when <c>shutdown</c> could not be written), then signals
/// termination, waits <see cref="LinkedDeviceDefaults.TerminateGraceSeconds"/> and kills; on a session that has ended already it
/// does nothing (the host may stop twice). Every write to stdin is bounded by
/// <see cref="LinkedDeviceDefaults.StdinWriteTimeoutSeconds"/>; a broken or stuck stdin ends the session (<c>stdinBroken</c>). Every
/// wait is measured on the injected time provider. Log lines carry the account id, fixed codes and field names only.
/// </summary>
/// <param name="process">The started helper</param>
/// <param name="start">Account, expected network, store path, keys, preview switch</param>
/// <param name="handler">Stores messages and deletions</param>
/// <param name="observer">Receives states, link events and the end</param>
/// <param name="timeProvider">Measures every limit</param>
/// <param name="logger">Logs codes</param>
public sealed class HelperSession(
    IHelperProcess process,
    HelperSessionStart start,
    IHelperLineHandler handler,
    IHelperSessionObserver observer,
    TimeProvider timeProvider,
    ILogger logger) : IAsyncDisposable
{
    private const string RevokeTimedOutMessage = "A deletion was not handled within the intake deadline.";

    private readonly HelperCommandWriter _writer = new(process.StandardInput);
    private readonly Channel<HelperLine> _lines = Channel.CreateBounded<HelperLine>(LinkedDeviceDefaults.MaxQueuedLines);
    private readonly CancellationTokenSource _stop = new();
    private readonly TaskCompletionSource<HelperSessionEnd> _ended = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly SemaphoreSlim _requestGate = new(1, 1);
    private readonly Lock _gate = new();
    private HelperSessionEnd? _endReason;
    private (string Type, TaskCompletionSource<HelperLine> Answer)? _awaited;
    private TaskCompletionSource? _yieldingRequest;
    private int _unlinksWaiting;
    private TaskCompletionSource _idle = CompletedIdle();
    private int _unanswered;
    private int _notified;
    private bool _stopping;
    private Task? _stderrTask;
    private DateTime? _otherLinesMinuteStartUtc;
    private int _otherLinesThisMinute;

    public HelperHello? Hello { get; private set; }

    public HelperStateReport? LastState { get; private set; }

    public DateTime StartedUtc { get; private set; }

    public DateTime? LastHeartbeatUtc { get; private set; }

    public DateTime? LastServerTrafficUtc { get; private set; }

    public bool Connected { get; private set; }

    public int Notified => Volatile.Read(ref _notified);

    public Task<HelperSessionEnd> Completion => _ended.Task;

    /// <returns>Null when the helper is started and answered; otherwise how the session ended (the process is then killed)</returns>
    public async Task<HelperSessionEnd?> OpenAsync(CancellationToken cancellationToken)
    {
        StartedUtc = timeProvider.GetUtcNow().UtcDateTime;
        _ = Task.Run(ReadStdoutAsync, CancellationToken.None);
        _stderrTask = Task.Run(
            () => new HelperStderrSink(start.AccountId, timeProvider, logger).RunAsync(process.StandardError, _stop.Token), CancellationToken.None);

        var helloLine = await NextLineAsync(LinkedDeviceDefaults.HelloTimeoutSeconds, cancellationToken);
        if (helloLine is null)
        {
            return await EndAsync(HelperSessionEndKind.TimedOut, HelperFaultCodes.HelloTimeout);
        }

        if (helloLine.Type != HelperContract.Hello || HelperLineParser.TryReadHello(helloLine, out var hello) is not null)
        {
            return await EndAsync(HelperSessionEndKind.ProtocolFault, HelperFaultCodes.UnexpectedLine);
        }

        if (hello!.Major != HelperContract.Major || hello.Network != start.Network)
        {
            await TryWriteAsync(token => _writer.ShutdownAsync(token));
            return await EndAsync(
                HelperSessionEndKind.Rejected,
                hello.Major != HelperContract.Major ? HelperFaultCodes.UnsupportedContract : HelperFaultCodes.WrongNetwork);
        }

        Hello = hello;
        if (!await TryWriteAsync(token => _writer.StartAsync(
                start.StorePath, start.StoreKey, start.IdKey, LinkedDeviceDefaults.DeviceName, start.PreviewEnabled, token)))
        {
            return await EndAsync(HelperSessionEndKind.Exited, HelperFaultCodes.StdinBroken);
        }

        var stateLine = await NextLineAsync(LinkedDeviceDefaults.StartAnswerTimeoutSeconds, cancellationToken);
        if (stateLine is null)
        {
            return await EndAsync(HelperSessionEndKind.TimedOut, HelperFaultCodes.StartTimeout);
        }

        if (stateLine.Type != HelperContract.State || HelperLineParser.TryReadState(stateLine, out var state) is not null)
        {
            return await EndAsync(HelperSessionEndKind.ProtocolFault, HelperFaultCodes.UnexpectedLine);
        }

        LastState = state;
        try
        {
            await observer.OnStateAsync(state!);
        }
        catch (Exception exception)
        {
            LogHandlerFailed(exception);
            return await EndAsync(HelperSessionEndKind.Faulted, HelperFaultCodes.HandlerFailed);
        }

        _ = Task.Run(LoopAsync, CancellationToken.None);
        return null;
    }

    public async Task<HelperStateReport?> StatusAsync(CancellationToken cancellationToken)
    {
        var line = await RequestAsync(
            token => _writer.StatusAsync(token), HelperContract.State, LinkedDeviceDefaults.StatusAnswerSeconds, cancellationToken);
        return line is not null && HelperLineParser.TryReadState(line, out var report) is null ? report : null;
    }

    public async Task<(int Count, bool Completed)?> DrainAsync(int maxSeconds, CancellationToken cancellationToken)
    {
        var line = await RequestAsync(
            token => _writer.ConnectDrainAsync(maxSeconds, token), HelperContract.Drained,
            maxSeconds + LinkedDeviceDefaults.DrainAnswerGraceSeconds, cancellationToken);
        return line is not null && HelperLineParser.TryReadDrained(line, out var count, out var completed) is null ? (count, completed) : null;
    }

    public async Task<bool?> UnlinkAsync(CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            _unlinksWaiting++;
            _yieldingRequest?.TrySetResult();
        }

        HelperLine? line;
        try
        {
            line = await RequestAsync(
                token => _writer.UnlinkAsync(token), HelperContract.Unlinked, LinkedDeviceDefaults.UnlinkTimeoutSeconds, cancellationToken,
                yieldsToUnlink: false);
        }
        finally
        {
            lock (_gate)
            {
                _unlinksWaiting--;
            }
        }

        return line is not null && HelperLineParser.TryReadUnlinked(line, out var confirmed) is null ? confirmed : null;
    }

    public Task ConnectStayAsync() => SendAsync(token => _writer.ConnectStayAsync(token));

    public Task DisconnectAsync() => SendAsync(token => _writer.DisconnectAsync(token));

    public Task ConfigureAsync(bool previewEnabled) => SendAsync(token => _writer.ConfigureAsync(previewEnabled, token));

    public Task LinkAsync(string method, string? phone) => SendAsync(token => _writer.LinkAsync(method, phone, token));

    public Task CancelLinkAsync() => SendAsync(token => _writer.CancelLinkAsync(token));

    public async Task ShutdownAsync()
    {
        Task idle;
        lock (_gate)
        {
            if (_endReason is not null)
            {
                return;
            }

            _stopping = true;
            idle = _idle.Task;
        }

        await WaitAsync(idle, LinkedDeviceDefaults.IntakeDeadlineSeconds);
        var written = await TryWriteAsync(token => _writer.ShutdownAsync(token));
        if (!written)
        {
            logger.LogWarning("Helper of account {AccountId}: {Code}", start.AccountId, HelperFaultCodes.StdinBroken);
        }

        if (!written || !await WaitAsync(process.WaitForExitAsync(CancellationToken.None), LinkedDeviceDefaults.ShutdownGraceSeconds))
        {
            process.SignalTerminate();
            await WaitAsync(process.WaitForExitAsync(CancellationToken.None), LinkedDeviceDefaults.TerminateGraceSeconds);
        }

        await EndAsync(HelperSessionEndKind.Stopped, null);
    }

    public async ValueTask DisposeAsync() => await EndAsync(HelperSessionEndKind.Stopped, null);

    private async Task ReadStdoutAsync()
    {
        var reader = new HelperLineReader(process.StandardOutput);
        try
        {
            while (!_stop.IsCancellationRequested)
            {
                var read = await reader.ReadLineAsync(_stop.Token);
                if (read.Kind == HelperLineReadKind.End)
                {
                    break;
                }

                if (read.Kind != HelperLineReadKind.Line)
                {
                    await FaultAsync(read.Kind == HelperLineReadKind.TooLong ? HelperFaultCodes.LineTooLong : HelperFaultCodes.NotJson, string.Empty);
                    return;
                }

                if (HelperLineParser.Parse(read.Text!, out var line) is { } fault)
                {
                    await FaultAsync(fault.Code, fault.Field);
                    return;
                }

                if (line!.Type == HelperContract.Heartbeat)
                {
                    if (HelperLineParser.TryReadHeartbeat(line, out var connected, out var traffic) is { } beatFault)
                    {
                        await FaultAsync(beatFault.Code, beatFault.Field);
                        return;
                    }

                    LastHeartbeatUtc = timeProvider.GetUtcNow().UtcDateTime;
                    Connected = connected;
                    LastServerTrafficUtc = traffic ?? LastServerTrafficUtc;
                    continue;
                }

                if (line.Type != HelperContract.Message && !CountOtherLine())
                {
                    await FaultAsync(HelperFaultCodes.LineFlood, HelperContract.TypeField);
                    return;
                }

                if (line.Type is HelperContract.State or HelperContract.Drained or HelperContract.Unlinked)
                {
                    Complete(line);
                }

                if (line.Type == HelperContract.Message)
                {
                    if (Interlocked.Increment(ref _unanswered) > 1)
                    {
                        await FaultAsync(HelperFaultCodes.WindowExceeded, HelperContract.TypeField);
                        return;
                    }

                    lock (_gate)
                    {
                        _idle = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                    }
                }

                await _lines.Writer.WriteAsync(line, _stop.Token);
            }
        }
        catch (Exception exception) when (exception is OperationCanceledException or IOException or ObjectDisposedException)
        {
        }
        finally
        {
            _lines.Writer.TryComplete();
        }
    }

    private bool CountOtherLine()
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        if (_otherLinesMinuteStartUtc is not { } minuteStart || now - minuteStart >= TimeSpan.FromMinutes(1))
        {
            _otherLinesMinuteStartUtc = now;
            _otherLinesThisMinute = 0;
        }

        return ++_otherLinesThisMinute <= LinkedDeviceDefaults.MaxOtherLinesPerMinute;
    }

    private async Task LoopAsync()
    {
        try
        {
            await foreach (var line in _lines.Reader.ReadAllAsync(_stop.Token))
            {
                if (!await HandleAsync(line))
                {
                    return;
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception exception)
        {
            LogHandlerFailed(exception);
            await EndAsync(HelperSessionEndKind.Faulted, HelperFaultCodes.HandlerFailed);
            return;
        }

        await EndAsync(HelperSessionEndKind.Exited, null);
    }

    private void LogHandlerFailed(Exception exception) =>
        logger.LogWarning(
            "Helper of account {AccountId}: {Code} ({ExceptionType})", start.AccountId, HelperFaultCodes.HandlerFailed,
            exception.GetType().Name);

    private async Task<bool> HandleAsync(HelperLine line)
    {
        switch (line.Type)
        {
            case HelperContract.Message:
                await HandleMessageAsync(line);
                return true;
            case HelperContract.State when HelperLineParser.TryReadState(line, out var report) is null:
                LastState = report;
                Connected = report!.State == HelperNetworkState.Connected || (Connected && report.State != HelperNetworkState.Idle);
                await observer.OnStateAsync(report);
                return true;
            case HelperContract.LinkStep when HelperLineParser.TryReadLinkStep(line, out var step) is null:
                await observer.OnLinkStepAsync(step!);
                return true;
            case HelperContract.Linked when HelperLineParser.TryReadLinked(line, out var self) is null:
                await observer.OnLinkedAsync(self!);
                return true;
            case HelperContract.LinkFailed when HelperLineParser.TryReadLinkFailed(line, out var reason) is null:
                await observer.OnLinkFailedAsync(reason!);
                return true;
            case HelperContract.Revoked when HelperLineParser.TryReadRevoked(line, out var externalId) is null:
                await RevokeAsync(externalId!);
                return true;
            case HelperContract.Error when HelperLineParser.TryReadError(line, out var code) is null:
                logger.LogWarning("Helper of account {AccountId} answered error {Code}", start.AccountId, code);
                return true;
            case HelperContract.Drained or HelperContract.Unlinked or HelperContract.Bye:
                return true;
            default:
                await FaultAsync(HelperFaultCodes.UnexpectedLine, HelperContract.TypeField);
                return false;
        }
    }

    private async Task RevokeAsync(string externalId)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(LinkedDeviceDefaults.IntakeDeadlineSeconds), timeProvider);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token, limit.Token);
        try
        {
            await handler.HandleRevokedAsync(start.AccountId, start.Network, externalId, linked.Token);
        }
        catch (OperationCanceledException exception) when (limit.IsCancellationRequested && !_stop.IsCancellationRequested)
        {
            throw new TimeoutException(RevokeTimedOutMessage, exception);
        }
    }

    private async Task HandleMessageAsync(HelperLine line)
    {
        TaskCompletionSource idle;
        lock (_gate)
        {
            idle = _idle;
        }

        var windowOpen = false;
        try
        {
            var fault = HelperLineParser.TryReadMessage(line, out var message, out var seq);
            if (fault is not null)
            {
                logger.LogWarning(
                    "Helper line {Seq} of account {AccountId} refused: {Code} {Field}", seq, start.AccountId, fault.Code, fault.Field);
                if (seq == 0)
                {
                    await FaultAsync(fault.Code, fault.Field);
                    return;
                }
            }

            var outcome = fault is null
                ? await handler.HandleMessageAsync(start.AccountId, start.Network, message!, _stop.Token)
                : LinkedDeviceIntakeOutcome.Invalid;
            Interlocked.Decrement(ref _unanswered);
            windowOpen = true;
            var acked = outcome is LinkedDeviceIntakeOutcome.Stored or LinkedDeviceIntakeOutcome.Duplicate
                or LinkedDeviceIntakeOutcome.DroppedByRule or LinkedDeviceIntakeOutcome.TooOld;
            if (!await TryWriteAsync(token => acked ? _writer.AckAsync(seq, token) : _writer.NackAsync(seq, NackReasonOf(outcome), token)))
            {
                logger.LogWarning("Helper line {Seq} of account {AccountId}: {Code}", seq, start.AccountId, HelperFaultCodes.AckUndelivered);
                await EndAsync(HelperSessionEndKind.Exited, HelperFaultCodes.StdinBroken);
            }
            else if (outcome == LinkedDeviceIntakeOutcome.Stored)
            {
                Interlocked.Increment(ref _notified);
            }
        }
        catch (OperationCanceledException) when (_stop.IsCancellationRequested)
        {
        }
        finally
        {
            if (!windowOpen)
            {
                Interlocked.Decrement(ref _unanswered);
            }

            idle.TrySetResult();
        }
    }

    private async Task<HelperLine?> RequestAsync(
        Func<CancellationToken, Task> send, string answerType, int waitSeconds, CancellationToken cancellationToken, bool yieldsToUnlink = true)
    {
        await _requestGate.WaitAsync(cancellationToken);
        try
        {
            var answer = new TaskCompletionSource<HelperLine>(TaskCreationOptions.RunContinuationsAsynchronously);
            var yielded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            lock (_gate)
            {
                _awaited = (answerType, answer);
                if (yieldsToUnlink)
                {
                    _yieldingRequest = yielded;
                    if (_unlinksWaiting > 0)
                    {
                        yielded.TrySetResult();
                    }
                }
            }

            if (yielded.Task.IsCompleted)
            {
                return null;
            }

            if (!await TryWriteAsync(send))
            {
                await EndAsync(HelperSessionEndKind.Exited, HelperFaultCodes.StdinBroken);
                return null;
            }

            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(waitSeconds), timeProvider);
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
            var finished = await Task.WhenAny(answer.Task, _ended.Task, yielded.Task, Task.Delay(Timeout.Infinite, linked.Token));
            return finished == answer.Task ? await answer.Task : null;
        }
        finally
        {
            lock (_gate)
            {
                _awaited = null;
                _yieldingRequest = null;
            }

            _requestGate.Release();
        }
    }

    private void Complete(HelperLine line)
    {
        lock (_gate)
        {
            if (_awaited is { } awaited && awaited.Type == line.Type)
            {
                awaited.Answer.TrySetResult(line);
            }
        }
    }

    private async Task SendAsync(Func<CancellationToken, Task> send)
    {
        if (!await TryWriteAsync(send))
        {
            await EndAsync(HelperSessionEndKind.Exited, HelperFaultCodes.StdinBroken);
        }
    }

    private async Task<bool> TryWriteAsync(Func<CancellationToken, Task> send)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(LinkedDeviceDefaults.StdinWriteTimeoutSeconds), timeProvider);
        try
        {
            var write = send(limit.Token);
            if (await Task.WhenAny(write, Task.Delay(Timeout.Infinite, limit.Token)) != write)
            {
                _ = write.ContinueWith(
                    stuck => stuck.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
                return false;
            }

            await write;
            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch (OperationCanceledException) when (limit.IsCancellationRequested)
        {
            return false;
        }
    }

    private async Task<HelperLine?> NextLineAsync(int waitSeconds, CancellationToken cancellationToken)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(waitSeconds), timeProvider);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        try
        {
            return await _lines.Reader.ReadAsync(linked.Token);
        }
        catch (Exception exception) when (exception is OperationCanceledException or ChannelClosedException)
        {
            return null;
        }
    }

    private async Task<bool> WaitAsync(Task task, int seconds)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(seconds), timeProvider);
        var finished = await Task.WhenAny(task, Task.Delay(Timeout.Infinite, limit.Token));
        return finished == task;
    }

    private async Task FaultAsync(string code, string field)
    {
        logger.LogWarning("Helper of account {AccountId} broke the contract: {Code} {Field}", start.AccountId, code, field);
        await EndAsync(HelperSessionEndKind.ProtocolFault, code);
    }

    private async Task<HelperSessionEnd> EndAsync(HelperSessionEndKind kind, string? code)
    {
        HelperSessionEnd end;
        lock (_gate)
        {
            if (_endReason is not null)
            {
                return _endReason;
            }

            end = kind == HelperSessionEndKind.Exited && _stopping ? new HelperSessionEnd(HelperSessionEndKind.Stopped, null) : new HelperSessionEnd(kind, code);
            _endReason = end;
        }

        await _stop.CancelAsync();
        await process.DisposeAsync();
        if (_stderrTask is not null)
        {
            await WaitAsync(_stderrTask, LinkedDeviceDefaults.TerminateGraceSeconds);
        }

        await observer.OnEndedAsync(end);
        _ended.TrySetResult(end);
        return end;
    }

    private static HelperNackReason NackReasonOf(LinkedDeviceIntakeOutcome outcome) => outcome switch
    {
        LinkedDeviceIntakeOutcome.Invalid => HelperNackReason.Invalid,
        LinkedDeviceIntakeOutcome.AccountGone => HelperNackReason.AccountGone,
        _ => HelperNackReason.Storage,
    };

    private static TaskCompletionSource CompletedIdle()
    {
        var idle = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        idle.TrySetResult();
        return idle;
    }
}
