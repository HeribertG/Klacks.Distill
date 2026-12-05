// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.OwnerNotifications;
using Klacks.Distill.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The application's own registrations can build everything the notification service resolves in a tick: both detectors (situations and security alerts), the ledger
/// and the dispatcher in a scope, one cooldown gate for the process and the one channel. The service itself is not started here
/// (the factory removes it, and it would swallow a failed resolution by design).
/// </summary>
[TestFixture]
public class OwnerNotificationRegistrationTests
{
    [SetUp]
    public async Task SetUp() => await TestDatabase.ResetAsync();

    [Test]
    public async Task The_scope_of_a_tick_resolves_detectors_ledger_dispatcher_and_channel_and_the_gate_is_shared()
    {
        await using var factory = new DistillApiFactory();

        using var scope = factory.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<OwnerNotificationDetector>().ShouldNotBeNull();
        scope.ServiceProvider.GetRequiredService<OwnerNotificationLedger>().ShouldNotBeNull();
        scope.ServiceProvider.GetRequiredService<SecurityAlertDetector>().ShouldNotBeNull();
        scope.ServiceProvider.GetRequiredService<ISecurityAlertRepository>().ShouldNotBeNull();
        scope.ServiceProvider.GetRequiredService<OwnerNotificationDispatcher>().ShouldNotBeNull();
        scope.ServiceProvider.GetRequiredService<IOwnerNotificationChannel>().ShouldNotBeNull();
        using var other = factory.Services.CreateScope();
        other.ServiceProvider.GetRequiredService<OwnerNotificationTestGate>()
            .ShouldBeSameAs(scope.ServiceProvider.GetRequiredService<OwnerNotificationTestGate>());
    }
}
