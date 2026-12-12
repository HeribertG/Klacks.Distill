// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The tally of recent cleanups: the hint shows when at least half of the last ten ran into the time limit, older attempts fall out of
/// the window, and with fewer attempts the threshold still counts from the slow ones.
/// </summary>
[TestFixture]
public class SpeechCleanupSlownessTallyTests
{
    [Test]
    public void Without_attempts_there_is_no_hint() => new SpeechCleanupSlownessTally().OftenSlow.ShouldBeFalse();

    [Test]
    public void Half_of_the_last_ten_slow_shows_the_hint_and_one_less_does_not()
    {
        var tally = new SpeechCleanupSlownessTally();
        for (var index = 0; index < SpeechCleanupServiceLimits.SlowWindow; index++)
        {
            tally.Record(index > SpeechCleanupServiceLimits.SlowWindow - SpeechCleanupServiceLimits.SlowThreshold);
        }

        tally.OftenSlow.ShouldBeFalse();

        tally.Record(true);

        tally.OftenSlow.ShouldBeTrue();
    }

    [Test]
    public void Slow_attempts_older_than_the_window_fall_out()
    {
        var tally = new SpeechCleanupSlownessTally();
        for (var index = 0; index < SpeechCleanupServiceLimits.SlowThreshold; index++)
        {
            tally.Record(true);
        }

        tally.OftenSlow.ShouldBeTrue();

        for (var index = 0; index < SpeechCleanupServiceLimits.SlowWindow; index++)
        {
            tally.Record(false);
        }

        tally.OftenSlow.ShouldBeFalse();
    }
}
