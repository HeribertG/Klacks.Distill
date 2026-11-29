// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// Moves a <see cref="ManualTimeProvider"/> in steps until a task ends, giving the code under test a short real moment after each
/// step, and returns the fake time that passed. A test asserts a limit with it instead of comparing two constants.
/// </summary>
internal static class FakeTimeSteps
{
    private const int RealPauseMilliseconds = 20;

    internal static async Task<TimeSpan> AdvanceUntilDoneAsync(ManualTimeProvider clock, Task task, TimeSpan step, int maxSteps)
    {
        var elapsed = TimeSpan.Zero;
        await Task.Delay(RealPauseMilliseconds);
        for (var index = 0; index < maxSteps && !task.IsCompleted; index++)
        {
            clock.Advance(step);
            elapsed += step;
            await Task.Delay(RealPauseMilliseconds);
        }

        if (!task.IsCompleted)
        {
            throw new TimeoutException($"The task did not end within {maxSteps} steps of fake time.");
        }

        return elapsed;
    }
}
