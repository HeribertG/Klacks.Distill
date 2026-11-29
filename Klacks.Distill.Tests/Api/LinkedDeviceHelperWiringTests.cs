// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Infrastructure.LinkedDevices;
using Klacks.Distill.Tests.Integration;
using Klacks.Distill.Tests.LinkedDevices;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The wiring stays inert for an owner who uses no linked device: the real application with its default helper configuration (the
/// supervisor's timer on, no binary path, no hash) and the REAL launcher, recorded, starts no helper process. With no account a tick
/// starts nothing, makes no id key and no store folder; with an account but no configured binary a tick starts nothing either and
/// shows <c>HelperMissing</c>. Each test runs a tick itself, so "nothing started" is never the result of a tick that did not run.
/// </summary>
[TestFixture]
public class LinkedDeviceHelperWiringTests
{
    private RecordingProcessLauncher _launcher = null!;
    private DistillApiFactory _factory = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _launcher = new RecordingProcessLauncher(new HelperProcessLauncher());
        _factory = new DistillApiFactory(
            services =>
            {
                services.RemoveAll<IHelperProcessLauncher>();
                services.AddSingleton<IHelperProcessLauncher>(_launcher);
            },
            helperSupervisorRuns: true);
        _factory.CreateClient().Dispose();
    }

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task With_the_default_configuration_and_no_account_the_app_runs_with_zero_helpers_and_zero_child_processes()
    {
        var options = _factory.Services.GetRequiredService<IOptions<LinkedDeviceHelperOptions>>().Value;
        (options.SupervisorEnabled, options.WhatsApp.Path, options.WhatsApp.Sha256, options.Signal.Path, options.Signal.Sha256)
            .ShouldBe((true, null, null, null, null));
        var supervisor = _factory.Services.GetRequiredService<HelperSupervisor>();
        _factory.Services.GetServices<IHostedService>().ShouldContain(supervisor);
        _factory.Services.GetRequiredService<ILinkedDeviceHelpers>().ShouldBeSameAs(supervisor);

        await supervisor.TickAsync(CancellationToken.None);
        await supervisor.WhenBackgroundDoneAsync();

        _launcher.ProcessIds.ShouldBeEmpty();
        _factory.HelperLauncher.Started.ShouldBeEmpty();
        supervisor.Snapshot().ShouldBeEmpty();
        Directory.Exists(_factory.HelperDataPath).ShouldBeFalse();
        await using var check = TestDatabase.CreateContext();
        (await check.LinkedDeviceKeys.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task With_the_default_configuration_an_account_starts_no_helper_and_shows_helper_missing()
    {
        var account = await IntakeHarness.SeedAsync();
        var supervisor = _factory.Services.GetRequiredService<HelperSupervisor>();

        await supervisor.TickAsync(CancellationToken.None);
        await supervisor.WhenBackgroundDoneAsync();

        _launcher.ProcessIds.ShouldBeEmpty();
        Directory.Exists(_factory.HelperDataPath).ShouldBeFalse();
        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.AsNoTracking().SingleAsync(row => row.Id == account)).LastError.ShouldBe(SourceAccountErrors.HelperMissing);
        (await check.LinkedDeviceKeys.CountAsync()).ShouldBe(0);
    }
}
