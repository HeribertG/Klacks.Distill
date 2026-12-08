// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Tests.Infrastructure;
using Klacks.Distill.Tests.LinkedDevices;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The supervisor on the test database with in-process fakes: start, drain schedule, the permanent connection for Signal, the
/// preview switch, verification failures, a missing store folder, no account at all, removal and disabling, the watchdog, the crash
/// limit, the terminal states, and a database outage while a line is handled (the session ends as a fault and the restart policy
/// applies). Time is the harness's fake clock.
/// </summary>
[TestFixture]
public class HelperSupervisorTests
{
    private const string DistillCategoryPrefix = "Klacks.Distill";

    private SupervisorHarness _harness = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _harness = new SupervisorHarness();
    }

    [TearDown]
    public async Task TearDown() => await _harness.DisposeAsync();

    [Test]
    public async Task An_enabled_whatsapp_account_gets_a_helper_whose_start_line_names_its_store_and_a_first_drain()
    {
        var (account, link, storeKey) = await _harness.SeedAsync();

        await _harness.TickAsync();

        _harness.Fakes.Started.Count.ShouldBe(1);
        var fake = _harness.Fakes.Last;
        var start = JsonDocument.Parse(await fake.WaitForTypeAsync("start")).RootElement;
        start.GetProperty("storePath").GetString().ShouldBe(_harness.Folders.StorePathOf(account, link));
        Convert.FromBase64String(start.GetProperty("storeKey").GetString()!).ShouldBe(storeKey);
        Convert.FromBase64String(start.GetProperty("idKey").GetString()!).Length.ShouldBe(32);
        await using (var check = TestDatabase.CreateContext())
        {
            var storedIdKey = _harness.Protector.Unprotect((await check.LinkedDeviceKeys.SingleAsync()).ProtectedKey);
            start.GetProperty("idKey").GetString().ShouldBe(storedIdKey);
        }

        _harness.Fakes.Started[0].Request.WorkingDirectory.ShouldBe(Path.GetDirectoryName(_harness.Folders.StorePathOf(account, link)));
        await fake.WaitForTypeAsync("connect");
        fake.Received.ShouldContain(line => line.Contains("\"drain\"", StringComparison.Ordinal) && line.Contains("\"maxSeconds\":90", StringComparison.Ordinal));
    }

    [Test]
    public async Task Without_an_account_a_verified_helper_is_never_started()
    {
        await _harness.TickAsync();
        _harness.Clock.Advance(TimeSpan.FromHours(1));
        await _harness.TickAsync();

        _harness.Fakes.Started.ShouldBeEmpty();
        _harness.Supervisor.Snapshot().ShouldBeEmpty();
        Directory.Exists(_harness.Options.DataPath).ShouldBeFalse();
        await using var check = TestDatabase.CreateContext();
        (await check.LinkedDeviceKeys.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task The_next_whatsapp_drain_comes_after_fifteen_minutes_and_not_before()
    {
        await _harness.SeedAsync();
        await _harness.TickAsync();
        var fake = _harness.Fakes.Last;
        await fake.WaitForCountAsync("connect", 1);

        _harness.Clock.Advance(TimeSpan.FromMinutes(14));
        await _harness.TickAsync();
        fake.ReceivedTypes.Count(type => type == "connect").ShouldBe(1);

        _harness.Clock.Advance(TimeSpan.FromMinutes(1));
        await _harness.TickAsync();
        await fake.WaitForCountAsync("connect", 2);
    }

    [Test]
    public async Task A_signal_account_stays_connected()
    {
        await _harness.SeedAsync(SourceKind.Signal);
        _harness.Fakes.Create = _ => new FakeHelper(FakeHelper.DefaultHello.Replace("\"whatsapp\"", "\"signal\""));

        await _harness.TickAsync();

        var connect = await _harness.Fakes.Last.WaitForTypeAsync("connect");
        connect.ShouldContain("\"stay\"");
    }

    [Test]
    public async Task A_changed_preview_switch_reaches_the_running_helper_at_the_next_tick()
    {
        var (account, _, _) = await _harness.SeedAsync();
        await _harness.TickAsync();
        await using (var context = TestDatabase.CreateContext())
        {
            await new SourceAccountRepository(context).SaveProcessingModeAsync(account, SourceProcessingMode.NotifyOnly, false, true, CancellationToken.None);
        }

        await _harness.TickAsync();

        (await _harness.Fakes.Last.WaitForTypeAsync("configure")).ShouldContain("\"previewEnabled\":false");
    }

    [Test]
    public async Task A_helper_that_is_not_configured_shows_helper_missing_and_one_with_another_hash_helper_rejected()
    {
        var (account, _, _) = await _harness.SeedAsync();
        _harness.Options.WhatsApp.Path = null;
        await _harness.TickAsync();
        (await _harness.AccountAsync(account)).LastError.ShouldBe(SourceAccountErrors.HelperMissing);

        _harness.Options.WhatsApp.Path = Path.Combine(_harness.DataPath, "distill-helper-binary");
        _harness.Options.WhatsApp.Sha256 = new string('0', 64);
        _harness.Clock.Advance(TimeSpan.FromSeconds(LinkedDeviceDefaults.MissingHelperRecheckSeconds));
        await _harness.TickAsync();
        (await _harness.AccountAsync(account)).LastError.ShouldBe(SourceAccountErrors.HelperRejected);
        _harness.Fakes.Started.ShouldBeEmpty();
    }

    [Test]
    public async Task An_account_whose_store_folder_is_missing_needs_a_new_link_and_no_helper_is_started()
    {
        var (account, _, _) = await _harness.SeedAsync(createFolder: false);

        await _harness.TickAsync();

        var stored = await _harness.AccountAsync(account);
        (stored.NeedsSignIn, stored.LastError).ShouldBe((true, SourceAccountErrors.SignInRequired));
        _harness.Fakes.Started.ShouldBeEmpty();
    }

    [Test]
    public async Task A_line_for_an_account_being_removed_is_nacked_account_gone_without_waiting()
    {
        var (account, _, _) = await _harness.SeedAsync();
        await _harness.TickAsync();
        var fake = _harness.Fakes.Last;
        await fake.WaitForTypeAsync("connect");
        using var held = await _harness.Lock.AcquireAsync(account, CancellationToken.None);

        _harness.Supervisor.BeginRemoval(account, HelperNetwork.WhatsApp);
        await fake.SendAsync(HelperSessionTests.Line(1, "R1"));

        (await fake.WaitForTypeAsync("nack")).ShouldBe("{\"t\":\"nack\",\"seq\":1,\"reason\":\"accountGone\"}");
        (await IntakeHarness.CountAsync()).ShouldBe((0, 0));
    }

    [Test]
    public async Task A_line_for_a_disabled_account_is_nacked_account_gone_and_the_helper_is_stopped()
    {
        var (account, _, _) = await _harness.SeedAsync();
        await _harness.TickAsync();
        var fake = _harness.Fakes.Last;
        await fake.WaitForTypeAsync("connect");
        await using (var context = TestDatabase.CreateContext())
        {
            await context.SourceAccounts.Where(row => row.Id == account).ExecuteUpdateAsync(setters => setters.SetProperty(row => row.IsEnabled, false));
        }

        await fake.SendAsync(HelperSessionTests.Line(1, "D1"));
        (await fake.WaitForTypeAsync("nack")).ShouldContain("accountGone");

        await _harness.TickAsync();
        await fake.WaitForTypeAsync("shutdown");
        (await IntakeHarness.CountAsync()).ShouldBe((0, 0));
    }

    [Test]
    public async Task A_line_before_logged_out_is_stored_and_the_account_then_needs_a_new_link()
    {
        var (account, link, _) = await _harness.SeedAsync();
        await _harness.TickAsync();
        var fake = _harness.Fakes.Last;
        await fake.WaitForTypeAsync("connect");

        await fake.SendAsync(HelperSessionTests.Line(1, "L1"));
        await fake.WaitForTypeAsync("ack");
        await fake.SendAsync("{\"t\":\"state\",\"state\":\"loggedOut\"}");
        fake.Exit();
        await _harness.Supervisor.WhenSessionEndedAsync(account);
        _harness.Clock.Advance(TimeSpan.FromMinutes(10));
        await _harness.TickAsync();

        (await IntakeHarness.CountAsync()).ShouldBe((1, 1));
        var stored = await _harness.AccountAsync(account);
        (stored.NeedsSignIn, stored.LastError).ShouldBe((true, SourceAccountErrors.SignInRequired));
        _harness.Fakes.Started.Count.ShouldBe(1);
        _harness.Folders.Exists(account, link).ShouldBeFalse();
    }

    [Test]
    public async Task Logged_out_deletes_the_store_folder_also_when_the_secret_has_become_unreadable()
    {
        var (account, link, _) = await _harness.SeedAsync();
        await _harness.TickAsync();
        var fake = _harness.Fakes.Last;
        await fake.WaitForTypeAsync("connect");
        _harness.Protector.UnprotectFails = true;

        await fake.SendAsync("{\"t\":\"state\",\"state\":\"loggedOut\"}");
        fake.Exit();
        await _harness.Supervisor.WhenSessionEndedAsync(account);

        _harness.Folders.Exists(account, link).ShouldBeFalse();
        (await _harness.AccountAsync(account)).NeedsSignIn.ShouldBeTrue();
    }

    [Test]
    public async Task A_missing_heartbeat_kills_and_restarts_the_helper()
    {
        _harness.SendHeartbeats = false;
        await _harness.SeedAsync();
        await _harness.TickAsync();
        var first = _harness.Fakes.Last;

        _harness.Clock.Advance(TimeSpan.FromSeconds(LinkedDeviceDefaults.HeartbeatMissingSeconds));
        await _harness.TickAsync();
        first.Process.Disposed.ShouldBeTrue();

        _harness.Clock.Advance(TimeSpan.FromSeconds(LinkedDeviceDefaults.RestartBackoffFirstSeconds));
        await _harness.TickAsync();
        _harness.Fakes.Started.Count.ShouldBe(2);
        _harness.Logs.Messages.ShouldContain(message => message.Contains("heartbeatMissing", StringComparison.Ordinal));
    }

    [Test]
    public async Task A_new_helper_program_restarts_the_running_helper_of_that_network_at_once()
    {
        await _harness.SeedAsync();
        await _harness.TickAsync();
        var first = _harness.Fakes.Last;

        _harness.Supervisor.UseNewBinary(HelperNetwork.Signal);
        await _harness.TickAsync();
        first.Process.Disposed.ShouldBeFalse();

        _harness.Supervisor.UseNewBinary(HelperNetwork.WhatsApp);
        await _harness.TickAsync();
        first.Process.Disposed.ShouldBeTrue();

        await _harness.TickAsync();
        _harness.Fakes.Started.Count.ShouldBe(2);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task A_database_outage_while_a_line_is_handled_ends_the_helper_as_a_crash_and_restarts_it_after_the_back_off(bool revoked)
    {
        var (account, _, _) = await _harness.SeedAsync();
        await _harness.TickAsync();
        var fake = _harness.Fakes.Last;
        await fake.WaitForTypeAsync("connect");

        _harness.Outage.Down = true;
        await fake.SendAsync(revoked
            ? "{\"t\":\"revoked\",\"externalId\":\"" + LinkedDeviceTestData.AnnaKey + ":O1\"}"
            : HelperSessionTests.Line(1, "O1"));
        await _harness.Supervisor.WhenSessionEndedAsync(account).WaitAsync(TimeSpan.FromSeconds(10));
        _harness.Outage.Down = false;

        fake.Process.Disposed.ShouldBeTrue();
        fake.ReceivedTypes.ShouldNotContain("ack");
        fake.ReceivedTypes.ShouldNotContain("nack");
        _harness.Logs.Messages.ShouldContain(message => message.Contains(HelperFaultCodes.HandlerFailed, StringComparison.Ordinal));
        _harness.Logs.Entries.Where(entry => entry.Category.StartsWith(DistillCategoryPrefix, StringComparison.Ordinal))
            .ShouldAllBe(entry => entry.ExceptionText == null && !entry.Message.Contains(DatabaseOutageInterceptor.Marker, StringComparison.Ordinal));

        _harness.Clock.Advance(TimeSpan.FromSeconds(LinkedDeviceDefaults.RestartBackoffFirstSeconds - 1));
        await _harness.TickAsync();
        _harness.Fakes.Started.Count.ShouldBe(1);

        _harness.Clock.Advance(TimeSpan.FromSeconds(1));
        await _harness.TickAsync();
        _harness.Fakes.Started.Count.ShouldBe(2);
        (await IntakeHarness.CountAsync()).ShouldBe((0, 0));
    }

    [Test]
    public async Task Six_crashes_in_an_hour_stop_the_restarts_and_show_helper_crashing()
    {
        var (account, _, _) = await _harness.SeedAsync();
        for (var crash = 0; crash < LinkedDeviceDefaults.CrashLimit; crash++)
        {
            await _harness.TickAsync();
            _harness.Fakes.Last.Exit();
            await _harness.Supervisor.WhenSessionEndedAsync(account);
            _harness.Clock.Advance(TimeSpan.FromMinutes(5));
        }

        await _harness.TickAsync();
        _harness.Fakes.Started.Count.ShouldBe(LinkedDeviceDefaults.CrashLimit);
        (await _harness.AccountAsync(account)).LastError.ShouldBe(SourceAccountErrors.HelperCrashing);

        _harness.Supervisor.Restart(account).ShouldBe(RestartHelperResult.Restarted);
        await _harness.TickAsync();
        _harness.Fakes.Started.Count.ShouldBe(LinkedDeviceDefaults.CrashLimit + 1);
    }

    [TestCase("{\"t\":\"state\",\"state\":\"outdated\"}", SourceAccountErrors.HelperOutdated)]
    [TestCase("{\"t\":\"state\",\"state\":\"keysInUse\"}", SourceAccountErrors.DeviceKeysInUse)]
    [TestCase("{\"t\":\"state\",\"state\":\"tempBanned\",\"until\":\"2026-11-29T09:00:00Z\"}", SourceAccountErrors.NetworkTemporaryBan)]
    public async Task Terminal_states_are_not_restarted(string state, string error)
    {
        var (account, _, _) = await _harness.SeedAsync();
        await _harness.TickAsync();
        var fake = _harness.Fakes.Last;
        await fake.WaitForTypeAsync("connect");

        await fake.SendAsync(state);
        await fake.WaitForTypeAsync("shutdown");
        await _harness.Supervisor.WhenSessionEndedAsync(account);
        _harness.Clock.Advance(TimeSpan.FromHours(2));
        await _harness.TickAsync();

        _harness.Fakes.Started.Count.ShouldBe(1);
        (await _harness.AccountAsync(account)).LastError.ShouldBe(error);
    }

    [Test]
    public async Task A_temporary_ban_ends_at_its_time_and_the_helper_starts_again()
    {
        var (account, _, _) = await _harness.SeedAsync();
        await _harness.TickAsync();
        var fake = _harness.Fakes.Last;
        await fake.WaitForTypeAsync("connect");
        await fake.SendAsync("{\"t\":\"state\",\"state\":\"tempBanned\",\"until\":\"2026-11-28T10:00:00Z\"}");
        await fake.WaitForTypeAsync("shutdown");
        await _harness.Supervisor.WhenSessionEndedAsync(account);

        _harness.Clock.Advance(TimeSpan.FromHours(1));
        await _harness.TickAsync();

        _harness.Fakes.Started.Count.ShouldBe(2);
    }

    [Test]
    public async Task Three_drains_without_completion_show_network_unreachable_and_each_drain_writes_the_sync_time()
    {
        var (account, _, _) = await _harness.SeedAsync();
        _harness.Fakes.Create = _ =>
        {
            var helper = new FakeHelper();
            var respond = helper.Respond;
            helper.Respond = line => line.Contains("\"drain\"", StringComparison.Ordinal)
                ? ["{\"t\":\"drained\",\"count\":0,\"completed\":false}"]
                : respond(line);
            return helper;
        };

        for (var drain = 0; drain < LinkedDeviceDefaults.DrainsWithoutCompletionForUnreachable; drain++)
        {
            await _harness.TickAsync();
            _harness.Clock.Advance(TimeSpan.FromMinutes(LinkedDeviceDefaults.WhatsAppDrainMinutes));
        }

        var stored = await _harness.AccountAsync(account);
        stored.LastError.ShouldBe(SourceAccountErrors.NetworkUnreachable);
        stored.LastSyncUtc.ShouldNotBeNull();
    }

    [Test]
    public async Task A_helper_unreachable_for_thirty_minutes_shows_network_unreachable()
    {
        var (account, _, _) = await _harness.SeedAsync(SourceKind.Signal);
        _harness.Fakes.Create = _ => new FakeHelper(FakeHelper.DefaultHello.Replace("\"whatsapp\"", "\"signal\""));
        await _harness.TickAsync();
        var fake = _harness.Fakes.Last;
        await WaitForStateAsync(HelperNetworkState.Connected);
        await SettleAsync(fake);

        await fake.SendAsync("{\"t\":\"state\",\"state\":\"unreachable\"}");
        await SettleAsync(fake);
        _harness.Clock.Advance(TimeSpan.FromMinutes(LinkedDeviceDefaults.NetworkUnreachableMinutes - 1));
        await fake.SendAsync("{\"t\":\"state\",\"state\":\"unreachable\"}");
        await SettleAsync(fake);
        (await _harness.AccountAsync(account)).LastError.ShouldBeNull();

        _harness.Clock.Advance(TimeSpan.FromMinutes(1));
        await fake.SendAsync("{\"t\":\"state\",\"state\":\"unreachable\"}");
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while ((await _harness.AccountAsync(account)).LastError != SourceAccountErrors.NetworkUnreachable && DateTime.UtcNow < deadline)
        {
            await Task.Delay(20);
        }

        (await _harness.AccountAsync(account)).LastError.ShouldBe(SourceAccountErrors.NetworkUnreachable);
    }

    [Test]
    public async Task Signal_traffic_writes_the_sync_time_at_most_once_a_minute()
    {
        var (account, _, _) = await _harness.SeedAsync(SourceKind.Signal);
        _harness.Fakes.Create = _ => new FakeHelper(FakeHelper.DefaultHello.Replace("\"whatsapp\"", "\"signal\""));
        _harness.SendHeartbeats = false;
        await _harness.TickAsync();
        var fake = _harness.Fakes.Last;

        await SendTrafficAsync(fake, SupervisorHarness.Now);
        await _harness.TickAsync();
        (await _harness.AccountAsync(account)).LastSyncUtc.ShouldBe(SupervisorHarness.Now);

        _harness.Clock.Advance(TimeSpan.FromSeconds(LinkedDeviceDefaults.LastSyncWriteMinSeconds / 2));
        await SendTrafficAsync(fake, SupervisorHarness.Now.AddSeconds(LinkedDeviceDefaults.LastSyncWriteMinSeconds / 2));
        await _harness.TickAsync();
        (await _harness.AccountAsync(account)).LastSyncUtc.ShouldBe(SupervisorHarness.Now);

        _harness.Clock.Advance(TimeSpan.FromSeconds(LinkedDeviceDefaults.LastSyncWriteMinSeconds / 2));
        await SendTrafficAsync(fake, SupervisorHarness.Now.AddSeconds(LinkedDeviceDefaults.LastSyncWriteMinSeconds));
        await _harness.TickAsync();
        (await _harness.AccountAsync(account)).LastSyncUtc.ShouldBe(SupervisorHarness.Now.AddSeconds(LinkedDeviceDefaults.LastSyncWriteMinSeconds));
    }

    [Test]
    public async Task A_database_outage_on_the_first_state_ends_the_helper_instead_of_leaving_it_running()
    {
        await _harness.SeedAsync();
        _harness.Fakes.Create = _ => AnsweringStartWith("{\"t\":\"state\",\"state\":\"primaryIdle\"}", outage: true);

        await TickIgnoringFailureAsync();
        _harness.Outage.Down = false;

        _harness.Fakes.Last.Process.Disposed.ShouldBeTrue();
        _harness.Supervisor.SessionsForTests().ShouldBeEmpty();
    }

    [Test]
    public async Task A_terminal_first_state_sends_shutdown_before_its_error_is_written()
    {
        await _harness.SeedAsync();
        _harness.Fakes.Create = _ => AnsweringStartWith("{\"t\":\"state\",\"state\":\"keysInUse\"}", outage: true);

        await TickIgnoringFailureAsync();
        _harness.Outage.Down = false;

        await _harness.Fakes.Last.WaitForTypeAsync("shutdown");
        _harness.Fakes.Last.Process.Disposed.ShouldBeTrue();
    }

    [TestCase(SourceKind.WhatsApp)]
    [TestCase(SourceKind.Signal)]
    public async Task A_terminal_first_state_keeps_its_error_and_nothing_is_connected(SourceKind kind)
    {
        var (account, _, _) = await _harness.SeedAsync(kind);
        var hello = kind == SourceKind.Signal ? FakeHelper.DefaultHello.Replace("\"whatsapp\"", "\"signal\"") : FakeHelper.DefaultHello;
        _harness.Fakes.Create = _ => AnsweringStartWith("{\"t\":\"state\",\"state\":\"outdated\"}", hello: hello);

        await _harness.TickAsync();
        var fake = _harness.Fakes.Last;
        await fake.WaitForTypeAsync("shutdown");
        await _harness.Supervisor.WhenSessionEndedAsync(account).WaitAsync(TimeSpan.FromSeconds(10));
        await _harness.TickAsync();

        (await _harness.AccountAsync(account)).LastError.ShouldBe(SourceAccountErrors.HelperOutdated);
        fake.ReceivedTypes.ShouldNotContain("connect");
        _harness.Fakes.Started.Count.ShouldBe(1);
    }

    [Test]
    public async Task Failures_of_distill_itself_do_not_count_toward_the_crash_limit()
    {
        var (account, _, _) = await _harness.SeedAsync();
        for (var failure = 0; failure < LinkedDeviceDefaults.CrashLimit; failure++)
        {
            await _harness.TickAsync();
            var fake = _harness.Fakes.Last;
            await fake.WaitForTypeAsync("start");
            _harness.Outage.Down = true;
            await fake.SendAsync(HelperSessionTests.Line(1, "F" + failure));
            await _harness.Supervisor.WhenSessionEndedAsync(account).WaitAsync(TimeSpan.FromSeconds(10));
            _harness.Outage.Down = false;
            _harness.Clock.Advance(TimeSpan.FromSeconds(LinkedDeviceDefaults.RestartBackoffMaxSeconds));
        }

        await _harness.TickAsync();

        _harness.Fakes.Started.Count.ShouldBe(LinkedDeviceDefaults.CrashLimit + 1);
        (await _harness.AccountAsync(account)).LastError.ShouldNotBe(SourceAccountErrors.HelperCrashing);
    }

    [Test]
    public async Task A_terminal_error_lost_to_a_database_outage_is_written_at_the_next_tick()
    {
        var (account, _, _) = await _harness.SeedAsync();
        await _harness.TickAsync();
        var fake = _harness.Fakes.Last;
        await fake.WaitForTypeAsync("connect");

        _harness.Outage.Down = true;
        await fake.SendAsync("{\"t\":\"state\",\"state\":\"outdated\"}");
        await _harness.Supervisor.WhenSessionEndedAsync(account).WaitAsync(TimeSpan.FromSeconds(10));
        await WaitForRefusedWriteAsync();
        _harness.Outage.Down = false;
        (await _harness.AccountAsync(account)).LastError.ShouldBeNull();

        await _harness.TickAsync();

        (await _harness.AccountAsync(account)).LastError.ShouldBe(SourceAccountErrors.HelperOutdated);
        _harness.Fakes.Started.Count.ShouldBe(1);
    }

    [Test]
    public async Task A_background_step_that_fails_is_logged_by_its_exception_type_only()
    {
        await _harness.SeedAsync();
        _harness.Fakes.Create = _ =>
        {
            var helper = new FakeHelper();
            var respond = helper.Respond;
            helper.Respond = line =>
            {
                if (!line.Contains("\"drain\"", StringComparison.Ordinal))
                {
                    return respond(line);
                }

                _harness.Outage.Down = true;
                return ["{\"t\":\"drained\",\"count\":0,\"completed\":true}"];
            };
            return helper;
        };

        await TickIgnoringFailureAsync();
        _harness.Outage.Down = false;

        _harness.Logs.Messages.ShouldContain(message => message.Contains("background step failed", StringComparison.Ordinal));
        _harness.Logs.Entries.Where(entry => entry.Category.StartsWith(DistillCategoryPrefix, StringComparison.Ordinal))
            .ShouldAllBe(entry => entry.ExceptionText == null && !entry.Message.Contains(DatabaseOutageInterceptor.Marker, StringComparison.Ordinal));
    }

    [Test]
    public async Task A_terminal_state_is_not_overwritten_by_helper_crashing_when_the_helper_then_breaks_the_contract()
    {
        var (account, _, _) = await _harness.SeedAsync();
        for (var crash = 0; crash < LinkedDeviceDefaults.CrashLimit - 1; crash++)
        {
            await _harness.TickAsync();
            _harness.Fakes.Last.Exit();
            await _harness.Supervisor.WhenSessionEndedAsync(account);
            _harness.Clock.Advance(TimeSpan.FromMinutes(5));
        }

        _harness.Fakes.Create = _ =>
        {
            var helper = new FakeHelper { ExitOnShutdown = false };
            var respond = helper.Respond;
            helper.Respond = line => FakeHelper.TypeOf(line) == "shutdown" ? [] : respond(line);
            return helper;
        };
        await _harness.TickAsync();
        var fake = _harness.Fakes.Last;
        await fake.WaitForTypeAsync("start");

        await fake.SendAsync("{\"t\":\"state\",\"state\":\"outdated\"}");
        await fake.WaitForTypeAsync("shutdown");
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while ((await _harness.AccountAsync(account)).LastError != SourceAccountErrors.HelperOutdated && DateTime.UtcNow < deadline)
        {
            await Task.Delay(20);
        }

        await fake.SendAsync("{\"t\":\"typing\"}");
        await _harness.Supervisor.WhenSessionEndedAsync(account).WaitAsync(TimeSpan.FromSeconds(10));
        await _harness.Supervisor.WhenBackgroundDoneAsync();

        (await _harness.AccountAsync(account)).LastError.ShouldBe(SourceAccountErrors.HelperOutdated);
    }

    [Test]
    public async Task A_rejected_helper_binary_is_not_checked_again_at_every_tick()
    {
        var (account, _, _) = await _harness.SeedAsync();
        _harness.Fakes.Create = _ => new FakeHelper(FakeHelper.DefaultHello.Replace("\"1.0\"", "\"2.0\""));
        await _harness.TickAsync();
        await _harness.Supervisor.WhenSessionEndedAsync(account).WaitAsync(TimeSpan.FromSeconds(10));
        await _harness.Supervisor.WhenBackgroundDoneAsync();
        (await _harness.AccountAsync(account)).LastError.ShouldBe(SourceAccountErrors.HelperRejected);
        var checks = _harness.Inspector.Checks;

        for (var tick = 0; tick < 3; tick++)
        {
            _harness.Clock.Advance(TimeSpan.FromSeconds(LinkedDeviceDefaults.SupervisorTickSeconds));
            await _harness.TickAsync();
        }

        _harness.Inspector.Checks.ShouldBe(checks);
        _harness.Fakes.Started.Count.ShouldBe(1);
    }

    [Test]
    public async Task A_step_that_fails_for_one_account_does_not_stop_the_tick_for_the_others()
    {
        await _harness.SeedAsync(SourceKind.Signal);
        var (whatsApp, _, _) = await _harness.SeedAsync();
        var starts = 0;
        _harness.Fakes.OnStart = _ =>
        {
            if (Interlocked.Increment(ref starts) == 1)
            {
                throw new ArgumentException(LinkedDeviceTestData.PreviewMarker);
            }
        };

        await _harness.TickAsync();

        _harness.Fakes.Started.Count.ShouldBe(1);
        _harness.Supervisor.Snapshot().Single(slot => slot.AccountId == whatsApp).Running.ShouldBeTrue();
        _harness.Logs.Messages.ShouldContain(message => message.Contains("the tick failed (ArgumentException)", StringComparison.Ordinal));
        _harness.Logs.AllText.ShouldNotContain(text => text.Contains(LinkedDeviceTestData.PreviewMarker, StringComparison.Ordinal));
    }

    [Test]
    [Platform(Include = "Win")]
    public async Task The_binary_cannot_be_opened_for_writing_from_its_check_until_the_helper_started_and_can_afterwards_on_windows()
    {
        await _harness.SeedAsync();
        bool? lockedAtStart = null;
        _harness.Fakes.OnStart = request => lockedAtStart = !CanOpenForWriting(request.FileName);

        await _harness.TickAsync();

        lockedAtStart.ShouldBe(true);
        CanOpenForWriting(_harness.Options.WhatsApp.Path!).ShouldBeTrue();
    }

    private static bool CanOpenForWriting(string path)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
    }

    private FakeHelper AnsweringStartWith(string state, bool outage = false, string hello = FakeHelper.DefaultHello)
    {
        var helper = new FakeHelper(hello);
        var respond = helper.Respond;
        helper.Respond = line =>
        {
            if (FakeHelper.TypeOf(line) != "start")
            {
                return respond(line);
            }

            if (outage)
            {
                _harness.Outage.Down = true;
            }

            return [state];
        };
        return helper;
    }

    private async Task TickIgnoringFailureAsync()
    {
        try
        {
            await _harness.TickAsync();
        }
        catch (Exception exception)
        {
            TestContext.Out.WriteLine($"The tick threw {exception.GetType().Name}.");
        }
    }

    private async Task WaitForStateAsync(HelperNetworkState state)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (_harness.Supervisor.SessionsForTests().Single().LastState?.State != state && DateTime.UtcNow < deadline)
        {
            await Task.Delay(10);
        }

        _harness.Supervisor.SessionsForTests().Single().LastState?.State.ShouldBe(state);
    }

    private async Task WaitForRefusedWriteAsync()
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (_harness.Outage.Refused == 0 && DateTime.UtcNow < deadline)
        {
            await Task.Delay(10);
        }

        _harness.Outage.Refused.ShouldBeGreaterThan(0);
    }

    private async Task SettleAsync(FakeHelper fake)
    {
        var answered = AnsweredErrors();
        await fake.SendAsync("{\"t\":\"error\",\"code\":\"unknownCommand\"}");
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (AnsweredErrors() == answered && DateTime.UtcNow < deadline)
        {
            await Task.Delay(10);
        }

        AnsweredErrors().ShouldBe(answered + 1);
    }

    private int AnsweredErrors() =>
        _harness.Logs.Messages.Count(message => message.Contains("answered error", StringComparison.Ordinal));

    private async Task SendTrafficAsync(FakeHelper fake, DateTime trafficUtc)
    {
        await fake.SendAsync("{\"t\":\"heartbeat\",\"connected\":true,\"lastServerTrafficUtc\":\""
            + trafficUtc.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture) + "\"}");
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (_harness.Supervisor.SessionsForTests().Single().LastServerTrafficUtc != trafficUtc && DateTime.UtcNow < deadline)
        {
            await Task.Delay(10);
        }
    }
}
