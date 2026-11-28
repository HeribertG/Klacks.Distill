// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The tally of unstored usage and its model gate must outlive a pass: a pass runs in a scope of its own, so the application registers
/// one <see cref="UsageRecordingBreaker"/> per process and hands it to every pipeline it builds (a pipeline without one would fall back
/// to a breaker of its own that dies with the scope).
/// </summary>
[TestFixture]
public class UsageRecordingBreakerRegistrationTests
{
    private static readonly DateOnly Day = new(2026, 11, 28);

    [SetUp]
    public async Task SetUp() => await TestDatabase.ResetAsync();

    [Test]
    public async Task Every_scope_gets_the_same_breaker_and_the_pipeline_of_a_scope_probes_that_one()
    {
        await using var factory = new DistillApiFactory();
        var breaker = factory.Services.GetRequiredService<UsageRecordingBreaker>();
        for (var failure = 0; failure < PipelineDefaults.FailedUsageWritesBeforeModelGateCloses; failure++)
        {
            breaker.RecordFailedWrite(Day, 0, 0);
        }

        using (var other = factory.Services.CreateScope())
        {
            other.ServiceProvider.GetRequiredService<UsageRecordingBreaker>().ShouldBeSameAs(breaker);
        }

        breaker.GateClosed.ShouldBeTrue();
        using (var scope = factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<DistillPipeline>().RunOnceAsync(CancellationToken.None);
        }

        breaker.GateClosed.ShouldBeFalse();
    }
}
