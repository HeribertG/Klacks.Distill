// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// A clock that moves only when a test calls <see cref="Advance"/>; timers created through it (for example the one behind a
/// cancellation source with a time limit) fire synchronously inside <see cref="Advance"/> once their due time is reached, and a
/// timer with a period (the one behind a periodic timer) keeps its cadence: it fires at most once per <see cref="Advance"/> and is
/// armed again for the next multiple of its period after its due time that lies strictly after the new time. The timestamp
/// (<see cref="TimeProvider.GetTimestamp"/>) is the clock's own instant in ticks, so elapsed time between two timestamps follows
/// <see cref="Advance"/> and nothing else.
/// </summary>
/// <param name="start">The starting instant</param>
internal sealed class ManualTimeProvider(DateTimeOffset start) : TimeProvider
{
    private readonly Lock _gate = new();
    private readonly List<ManualTimer> _timers = [];
    private DateTimeOffset _now = start;
    private TaskCompletionSource? _nextTimerCreated;
    private int _timersCreated;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override long GetTimestamp() => GetUtcNow().UtcTicks;

    public override DateTimeOffset GetUtcNow()
    {
        lock (_gate)
        {
            return _now;
        }
    }

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new ManualTimer(this, callback, state);
        timer.Change(dueTime, period);
        TaskCompletionSource? created;
        lock (_gate)
        {
            _timers.Add(timer);
            _timersCreated++;
            created = _nextTimerCreated;
            _nextTimerCreated = null;
        }

        created?.TrySetResult();
        return timer;
    }

    /// <summary>
    /// How many timers were created through this clock so far.
    /// </summary>
    internal int TimersCreated
    {
        get
        {
            lock (_gate)
            {
                return _timersCreated;
            }
        }
    }

    /// <summary>
    /// Completes when the next timer is created through this clock, so a test can wait until the code under test reached its next
    /// bounded wait before it moves the clock again.
    /// </summary>
    internal Task NextTimerCreated()
    {
        lock (_gate)
        {
            _nextTimerCreated ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            return _nextTimerCreated.Task;
        }
    }

    internal void Advance(TimeSpan by)
    {
        List<ManualTimer> due;
        lock (_gate)
        {
            _now += by;
            due = _timers.Where(timer => timer.DueAt is { } at && at <= _now).ToList();
            foreach (var timer in due)
            {
                timer.DueAt = timer.Period is { } period && timer.DueAt is { } dueAt
                    ? dueAt + TimeSpan.FromTicks(period.Ticks * (((_now - dueAt).Ticks / period.Ticks) + 1))
                    : null;
            }
        }

        foreach (var timer in due)
        {
            timer.Fire();
        }
    }

    private sealed class ManualTimer(ManualTimeProvider owner, TimerCallback callback, object? state) : ITimer
    {
        internal DateTimeOffset? DueAt { get; set; }

        internal TimeSpan? Period { get; private set; }

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            DueAt = dueTime == Timeout.InfiniteTimeSpan ? null : owner.GetUtcNow() + dueTime;
            Period = period == Timeout.InfiniteTimeSpan || period == TimeSpan.Zero ? null : period;
            return true;
        }

        public void Dispose()
        {
            DueAt = null;
            Period = null;
        }

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }

        internal void Fire() => callback(state);
    }
}
