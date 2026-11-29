// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Concurrency;
using Klacks.Distill.Api.Infrastructure.LinkedDevices;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Tests.Infrastructure;
using Klacks.Distill.Tests.LinkedDevices;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The connection test and the removal of a linked-device account against the real supervisor, the real link flow and the in-process
/// fake: the result kinds, no account lock held during a test drain, the remote unlink with its done/failed outcome, the waiting for a
/// line in flight, the rows (references and notes) and the store folder removed in every case, a removal that fails or is cancelled
/// leaving the helper free to start again (M8), and a removal during a pending link that cancels the link or unlinks the newly
/// linked device (the C4a window between the saved link and its adoption).
/// </summary>
[TestFixture]
public class LinkedDeviceAccountSessionTests
{
    private const string LinkingStep = "{\"t\":\"linkStep\",\"display\":\"qr\",\"data\":\"qr-secret-data-9f2a\",\"expiresUtc\":\"2026-11-28T09:01:00Z\"}";

    private static readonly string OwnerLinked =
        "{\"t\":\"linked\",\"self\":{\"key\":\"" + LinkedDeviceTestData.SelfKey + "\",\"name\":\"Owner\",\"phoneLast2\":\"42\"}}";

    private SupervisorHarness _harness = null!;
    private LinkedDeviceLinking _linking = null!;
    private InMemoryPendingLinkStore _store = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _harness = new SupervisorHarness();
        _store = new InMemoryPendingLinkStore();
        _linking = new LinkedDeviceLinking(
            _harness.ScopeFactory, _harness.Supervisor, _store, _harness.Protector, new MailboxCreationLock(),
            _harness.Lock, _harness.Clock, new CapturingLogger<LinkedDeviceLinking>(_harness.Logs));
    }

    [TearDown]
    public async Task TearDown()
    {
        await _linking.EndAllAsync();
        await _harness.DisposeAsync();
    }

    [Test]
    public async Task A_running_connected_helper_tests_connected()
    {
        var (account, _, _) = await _harness.SeedAsync(SourceKind.Signal);
        _harness.Fakes.Create = _ => SignalFake("connected");
        await _harness.TickAsync();

        var result = await Session().TestAsync(account, CancellationToken.None);

        (result!.Ok, result.Kind, result.MessageCount).ShouldBe((true, SourceConnectionTestKind.Connected, null));
    }

    [Test]
    public async Task An_idle_whatsapp_helper_drains_for_its_test_without_holding_the_account_lock()
    {
        var (account, _, _) = await _harness.SeedAsync();
        await _harness.TickAsync();
        var fake = _harness.Fakes.Last;
        var connectsBefore = fake.ReceivedTypes.Count(type => type == "connect");
        fake.Respond = line => FakeHelper.TypeOf(line) switch
        {
            "status" => [FakeHelper.IdleState],
            _ => [],
        };

        var testing = Session().TestAsync(account, CancellationToken.None);
        await fake.WaitForCountAsync("connect", connectsBefore + 1);
        (await _harness.Lock.TryAcquireAsync(account, TimeSpan.FromMilliseconds(100), CancellationToken.None))!.Dispose();
        await fake.SendAsync("{\"t\":\"drained\",\"count\":0,\"completed\":true}");

        (await testing.WaitAsync(TimeSpan.FromSeconds(10)))!.Kind.ShouldBe(SourceConnectionTestKind.Connected);
        fake.Received.Last(line => FakeHelper.TypeOf(line) == "connect").ShouldContain("\"maxSeconds\":20");
    }

    [Test]
    public async Task A_helper_that_is_not_configured_tests_helper_missing_and_an_unlinked_account_sign_in_required()
    {
        var (missing, _, _) = await _harness.SeedAsync();
        _harness.Options.WhatsApp.Path = null;
        await _harness.TickAsync();
        (await Session().TestAsync(missing, CancellationToken.None))!.Kind.ShouldBe(SourceConnectionTestKind.HelperMissing);

        await MarkNeedsSignInAsync(missing);

        (await Session().TestAsync(missing, CancellationToken.None))!.Kind.ShouldBe(SourceConnectionTestKind.SignInRequired);
        (await Session().TestAsync(Guid.NewGuid(), CancellationToken.None)).ShouldBeNull();
    }

    [Test]
    public async Task Delete_unlinks_the_running_helper_and_removes_account_references_notes_and_store()
    {
        var (account, link, _) = await _harness.SeedAsync();
        await _harness.TickAsync();
        var fake = _harness.Fakes.Last;
        await fake.SendAsync(HelperSessionTests.Line(1, "W1"));
        await fake.WaitForTypeAsync("ack");
        (await IntakeHarness.CountAsync()).ShouldBe((1, 1));

        var outcome = await Session().UnlinkAndRemoveAsync(account, CancellationToken.None);

        (outcome.Removed, outcome.RemoteLogout).ShouldBe((true, RemoteLogoutResult.Done));
        fake.ReceivedTypes.ShouldContain("unlink");
        fake.Process.Disposed.ShouldBeTrue();
        _harness.Folders.Exists(account, link).ShouldBeFalse();
        Directory.Exists(Path.GetDirectoryName(Path.GetDirectoryName(_harness.Folders.StorePathOf(account, link)))).ShouldBeFalse();
        (await IntakeHarness.CountAsync()).ShouldBe((0, 0));
        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.CountAsync()).ShouldBe(0);
        _harness.Supervisor.Snapshot().ShouldBeEmpty();
    }

    [Test]
    public async Task A_delete_while_a_line_waits_for_the_account_lock_still_gets_its_confirmed_unlink()
    {
        var (account, _, _) = await _harness.SeedAsync();
        await _harness.TickAsync();
        var fake = _harness.Fakes.Last;
        var held = await _harness.Lock.AcquireAsync(account, CancellationToken.None);
        await fake.SendAsync(HelperSessionTests.Line(1, "W1"));
        await Task.Delay(200);

        var removing = Session().UnlinkAndRemoveAsync(account, CancellationToken.None);
        await Task.Delay(200);
        held.Dispose();

        (await removing.WaitAsync(TimeSpan.FromSeconds(10))).RemoteLogout.ShouldBe(RemoteLogoutResult.Done);
        fake.ReceivedTypes.ShouldContain("unlink");
    }

    [Test]
    public async Task The_unlink_answer_is_read_while_a_line_is_stuck_in_the_intake()
    {
        var (account, _, _) = await _harness.SeedAsync();
        await _harness.TickAsync();
        var fake = _harness.Fakes.Last;
        using var held = await _harness.Lock.AcquireAsync(account, CancellationToken.None);
        await fake.SendAsync(HelperSessionTests.Line(1, "S1"));
        await Task.Delay(200);

        var unlinked = await _harness.Supervisor.UnlinkAsync(account, CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10));

        unlinked.ShouldBe(RemoteLogoutResult.Done);
        fake.ReceivedTypes.ShouldNotContain("ack");
    }

    [Test]
    public async Task Delete_without_a_helper_starts_one_for_the_unlink()
    {
        var (account, _, _) = await _harness.SeedAsync(SourceKind.Signal);
        _harness.Fakes.Create = _ => SignalFake("idle");

        var outcome = await Session().UnlinkAndRemoveAsync(account, CancellationToken.None);

        outcome.RemoteLogout.ShouldBe(RemoteLogoutResult.Done);
        _harness.Fakes.Started.Count.ShouldBe(1);
        _harness.Fakes.Last.ReceivedTypes.ShouldBe(["start", "unlink"]);
        _harness.Fakes.Last.Process.Disposed.ShouldBeTrue();
    }

    [Test]
    public async Task Delete_reports_failed_when_the_helper_does_not_confirm_or_is_missing_and_still_removes_the_rows()
    {
        var (unconfirmed, _, _) = await _harness.SeedAsync();
        await _harness.TickAsync();
        _harness.Fakes.Last.Respond = line => FakeHelper.TypeOf(line) == "unlink" ? ["{\"t\":\"unlinked\",\"confirmed\":false}"] : [];
        (await Session().UnlinkAndRemoveAsync(unconfirmed, CancellationToken.None)).RemoteLogout.ShouldBe(RemoteLogoutResult.Failed);

        var (missing, _, _) = await _harness.SeedAsync(SourceKind.Signal);
        _harness.Options.Signal.Path = null;
        (await Session().UnlinkAndRemoveAsync(missing, CancellationToken.None)).RemoteLogout.ShouldBe(RemoteLogoutResult.Failed);

        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task Delete_of_an_account_unlinked_on_the_phone_reports_failed_without_a_helper()
    {
        var (account, _, _) = await _harness.SeedAsync();
        await MarkNeedsSignInAsync(account);

        (await Session().UnlinkAndRemoveAsync(account, CancellationToken.None)).RemoteLogout.ShouldBe(RemoteLogoutResult.Failed);
        _harness.Fakes.Started.ShouldBeEmpty();
    }

    [Test]
    public async Task The_unlink_wait_is_bounded_by_its_fake_time()
    {
        var (account, _, _) = await _harness.SeedAsync();
        await _harness.TickAsync();
        _harness.Fakes.Last.Respond = _ => [];
        _harness.Fakes.Last.ExitOnUnlink = false;

        var removing = Session().UnlinkAndRemoveAsync(account, CancellationToken.None);
        var elapsed = await FakeTimeSteps.AdvanceUntilDoneAsync(_harness.Clock, removing, TimeSpan.FromSeconds(1), 30);

        (await removing).RemoteLogout.ShouldBe(RemoteLogoutResult.Failed);
        elapsed.ShouldBe(TimeSpan.FromSeconds(LinkedDeviceDefaults.UnlinkTimeoutSeconds));
    }

    [Test]
    public async Task A_delete_cancelled_while_it_waits_for_the_account_lock_leaves_the_helper_taking_lines()
    {
        var (account, _, _) = await _harness.SeedAsync();
        await _harness.TickAsync();
        var fake = _harness.Fakes.Last;
        var held = await _harness.Lock.AcquireAsync(account, CancellationToken.None);
        using var cancel = new CancellationTokenSource();

        var removing = Session().UnlinkAndRemoveAsync(account, cancel.Token);
        await Task.Delay(200);
        await cancel.CancelAsync();
        await Should.ThrowAsync<OperationCanceledException>(removing.WaitAsync(TimeSpan.FromSeconds(10)));
        held.Dispose();

        await fake.SendAsync(HelperSessionTests.Line(1, "K1"));
        (await fake.WaitForTypeAsync("ack")).ShouldBe("{\"t\":\"ack\",\"seq\":1}");
        fake.ReceivedTypes.ShouldNotContain("unlink");
        _harness.Supervisor.Snapshot().Single(item => item.AccountId == account).Network.ShouldBe(HelperNetwork.WhatsApp);
    }

    [Test]
    public async Task A_delete_whose_row_removal_fails_leaves_the_account_and_lets_its_signal_helper_start_again()
    {
        var (account, _, _) = await _harness.SeedAsync(SourceKind.Signal);
        _harness.Fakes.Create = _ => SignalFake("connected");
        var stored = await _harness.AccountAsync(account);
        var failing = Substitute.For<ISourceAccountRepository>();
        failing.FindAsync(account, Arg.Any<CancellationToken>()).Returns(stored);
        failing.RemoveAsync(account, Arg.Any<CancellationToken>()).ThrowsAsync(new InvalidOperationException("database down"));

        await Should.ThrowAsync<InvalidOperationException>(Session(failing).UnlinkAndRemoveAsync(account, CancellationToken.None));
        await _harness.TickAsync();

        (await _harness.AccountAsync(account)).Id.ShouldBe(account);
        _harness.Fakes.Started.Count.ShouldBe(2);
        _harness.Supervisor.Snapshot().Single(item => item.AccountId == account)
            .ShouldSatisfyAllConditions(item => item.Network.ShouldBe(HelperNetwork.Signal), item => item.Running.ShouldBeTrue());
    }

    [Test]
    public async Task A_delete_while_a_relink_waits_for_the_phone_cancels_the_link_and_deletes_its_store()
    {
        var (account, _, _) = await _harness.SeedAsync();
        await MarkNeedsSignInAsync(account);
        _harness.Fakes.Create = _ => LinkingHelper();
        var link = (await _linking.StartRelinkAsync(account, new RelinkInput { Method = LinkMethod.Qr }, CancellationToken.None)).LinkId!.Value;
        var fake = _harness.Fakes.Last;
        await fake.WaitForTypeAsync("link");

        var outcome = await Session().UnlinkAndRemoveAsync(account, CancellationToken.None);

        (outcome.Removed, outcome.RemoteLogout).ShouldBe((true, RemoteLogoutResult.Failed));
        fake.ReceivedTypes.ShouldContain("cancelLink");
        fake.ReceivedTypes.ShouldNotContain("unlink");
        fake.Process.Disposed.ShouldBeTrue();
        (await _linking.GetAsync(link))!.Reason.ShouldBe(LinkFailureReason.Cancelled);
        _harness.Folders.Exists(account, link).ShouldBeFalse();
    }

    [Test]
    public async Task A_delete_while_a_linked_relink_waits_to_be_stored_unlinks_the_new_device_and_starts_no_other_helper()
    {
        var (account, _, _) = await _harness.SeedAsync();
        await MarkNeedsSignInAsync(account);
        _harness.Fakes.Create = _ => LinkingHelper();
        var link = (await _linking.StartRelinkAsync(account, new RelinkInput { Method = LinkMethod.Qr }, CancellationToken.None)).LinkId!.Value;
        var fake = _harness.Fakes.Last;
        await fake.WaitForTypeAsync("link");
        var held = await _harness.Lock.AcquireAsync(account, CancellationToken.None);
        await fake.SendAsync(OwnerLinked);
        await WaitUntilAsync(() => _store.Find(link)!.Gate.CurrentCount == 0);

        var removing = Session().UnlinkAndRemoveAsync(account, CancellationToken.None);
        await Task.Delay(200);
        held.Dispose();
        var outcome = await removing.WaitAsync(TimeSpan.FromSeconds(10));

        (outcome.Removed, outcome.RemoteLogout).ShouldBe((true, RemoteLogoutResult.Done));
        fake.ReceivedTypes.Count(type => type == "unlink").ShouldBe(1);
        fake.Process.Disposed.ShouldBeTrue();
        _harness.Fakes.Started.Count.ShouldBe(1);
        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.CountAsync()).ShouldBe(0);
        _harness.Supervisor.Snapshot().ShouldBeEmpty();
        (await _linking.GetAsync(link))!.Phase.ShouldBeOneOf(LinkPhase.Done, LinkPhase.Failed);
    }

    [Test]
    public async Task A_link_that_completes_during_a_removal_is_unlinked_instead_of_adopted_and_the_removal_uses_that_answer()
    {
        var (account, _, _) = await _harness.SeedAsync();
        await MarkNeedsSignInAsync(account);
        _harness.Fakes.Create = _ => LinkingHelper();
        var link = (await _linking.StartRelinkAsync(account, new RelinkInput { Method = LinkMethod.Qr }, CancellationToken.None)).LinkId!.Value;
        var fake = _harness.Fakes.Last;
        await fake.WaitForTypeAsync("link");
        _harness.Supervisor.BeginRemoval(account, HelperNetwork.WhatsApp);

        await fake.SendAsync(OwnerLinked);
        await fake.WaitForTypeAsync("unlink");
        await WaitUntilAsync(() => fake.Process.Disposed);

        (await _harness.Supervisor.UnlinkAsync(account, CancellationToken.None)).ShouldBe(RemoteLogoutResult.Done);
        _harness.Fakes.Started.Count.ShouldBe(1);
        _harness.Supervisor.Snapshot().Single(item => item.AccountId == account).Running.ShouldBeFalse();
        await WaitUntilAsync(() => _linking.GetAsync(link).GetAwaiter().GetResult()?.Phase == LinkPhase.Done);
    }

    [Test]
    public async Task A_linked_helper_whose_account_was_removed_before_its_adoption_is_unlinked_and_not_kept()
    {
        var accountId = Guid.NewGuid();
        var linkId = Guid.NewGuid();
        _harness.Fakes.Create = _ => LinkingHelper();
        var opening = await _harness.Supervisor.StartLinkSessionAsync(
            new LinkSessionRequest(accountId, linkId, HelperNetwork.WhatsApp, new byte[LinkedDeviceStoredSecret.StoreKeyBytes], LinkMethod.Qr, null),
            Substitute.For<ILinkSessionListener>(), CancellationToken.None);
        var fake = _harness.Fakes.Last;
        await fake.WaitForTypeAsync("link");

        await _harness.Supervisor.StopAndForgetAsync(accountId);
        await _harness.Supervisor.AdoptAsync(accountId, HelperNetwork.WhatsApp, opening.Session!, "protected");

        fake.ReceivedTypes.ShouldContain("unlink");
        fake.Process.Disposed.ShouldBeTrue();
        _harness.Supervisor.Snapshot().ShouldBeEmpty();
    }

    [Test]
    public async Task A_probe_of_a_silent_helper_answers_no_hello_after_its_fake_time()
    {
        _harness.Fakes.Create = _ => new FakeHelper(hello: null);

        var listing = _harness.Supervisor.ListHelpersAsync(CancellationToken.None);
        var elapsed = await FakeTimeSteps.AdvanceUntilDoneAsync(_harness.Clock, listing, TimeSpan.FromSeconds(1), 60);

        (await listing).ShouldAllBe(helper => !helper.Available && helper.Reason == HelperUnavailableReason.NoHello);
        elapsed.ShouldBe(TimeSpan.FromSeconds(LinkedDeviceDefaults.HelperProbeSeconds * 2));
        _harness.Fakes.Started.ShouldAllBe(started => !started.Helper.Received.Any(line => FakeHelper.TypeOf(line) == "start"));
        _harness.Fakes.Started.ShouldAllBe(started => started.Helper.Process.Disposed);
    }

    [Test]
    public async Task Adopting_a_session_the_supervisor_did_not_open_is_refused_with_an_argument_exception()
    {
        var foreign = Substitute.For<ILinkedDeviceLinkSession>();

        var refused = await Should.ThrowAsync<ArgumentException>(
            _harness.Supervisor.AdoptAsync(Guid.NewGuid(), HelperNetwork.WhatsApp, foreign, "protected"));

        refused.ParamName.ShouldBe("session");
    }

    [Test]
    public async Task A_probe_that_got_no_hello_in_time_is_not_kept_and_the_next_call_probes_again()
    {
        _harness.Fakes.Create = index => index == 0 ? new FakeHelper(hello: null) : new FakeHelper();
        var first = _harness.Supervisor.ListHelpersAsync(CancellationToken.None);
        await FakeTimeSteps.AdvanceUntilDoneAsync(_harness.Clock, first, TimeSpan.FromSeconds(1), 60);
        (await first).Single(helper => helper.Network == HelperNetwork.WhatsApp).Reason.ShouldBe(HelperUnavailableReason.NoHello);

        var second = await _harness.Supervisor.ListHelpersAsync(CancellationToken.None);

        second.Single(helper => helper.Network == HelperNetwork.WhatsApp).Available.ShouldBeTrue();
        _harness.Fakes.Started.Count.ShouldBe(3);
    }

    [Test]
    public async Task A_cancelled_request_does_not_cut_the_probe_short_and_leaves_no_no_hello_behind()
    {
        _harness.Fakes.Create = index => index == 0 ? new FakeHelper(hello: null) : new FakeHelper();
        using var cancel = new CancellationTokenSource();
        var first = _harness.Supervisor.ListHelpersAsync(cancel.Token);
        await cancel.CancelAsync();
        await FakeTimeSteps.AdvanceUntilDoneAsync(_harness.Clock, first, TimeSpan.FromSeconds(1), 60);

        var second = await _harness.Supervisor.ListHelpersAsync(CancellationToken.None);

        second.Single(helper => helper.Network == HelperNetwork.WhatsApp).Available.ShouldBeTrue();
    }

    [Test]
    public async Task A_probe_whose_start_failed_is_not_kept()
    {
        var starts = 0;
        _harness.Fakes.OnStart = _ =>
        {
            if (Interlocked.Increment(ref starts) == 1)
            {
                throw new IOException("start failed");
            }
        };
        var first = await _harness.Supervisor.ListHelpersAsync(CancellationToken.None);
        first.Single(helper => helper.Network == HelperNetwork.WhatsApp).Reason.ShouldBe(HelperUnavailableReason.NoHello);

        var second = await _harness.Supervisor.ListHelpersAsync(CancellationToken.None);

        second.Single(helper => helper.Network == HelperNetwork.WhatsApp).Available.ShouldBeTrue();
    }

    [Test]
    public async Task A_probe_reads_only_the_hello_and_sends_shutdown_and_its_answer_is_kept()
    {
        var helpers = await _harness.Supervisor.ListHelpersAsync(CancellationToken.None);
        await _harness.Supervisor.ListHelpersAsync(CancellationToken.None);

        helpers.Single(helper => helper.Network == HelperNetwork.WhatsApp)
            .ShouldSatisfyAllConditions(
                helper => helper.Available.ShouldBeTrue(), helper => helper.HelperVersion.ShouldBe("0.0.0-fake"),
                helper => helper.BuiltUtc.ShouldBe(new DateTime(2026, 11, 28, 8, 0, 0, DateTimeKind.Utc)));
        helpers.Single(helper => helper.Network == HelperNetwork.Signal).Reason.ShouldBe(HelperUnavailableReason.WrongNetwork);
        _harness.Fakes.Started.Count.ShouldBe(2);
        _harness.Fakes.Started.ShouldAllBe(started => started.Helper.ReceivedTypes.SequenceEqual(new[] { "shutdown" }));
        _harness.Fakes.Started.ShouldAllBe(started => !started.Request.WorkingDirectory.StartsWith(_harness.Options.DataPath!));
    }

    [TestCase(HelperNetwork.WhatsApp, 21, true)]
    [TestCase(HelperNetwork.WhatsApp, 20, false)]
    [TestCase(HelperNetwork.Signal, 60, true)]
    [TestCase(HelperNetwork.Signal, 59, false)]
    public async Task The_age_warning_starts_at_21_days_for_whatsapp_and_60_for_signal(HelperNetwork network, int ageDays, bool warning)
    {
        var built = SupervisorHarness.Now.AddDays(-ageDays).ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
        _harness.Fakes.Create = _ => new FakeHelper(FakeHelper.DefaultHello
            .Replace("2026-11-28T08:00:00Z", built)
            .Replace("\"whatsapp\"", "\"" + LinkedDeviceNetworks.WireName(network) + "\""));

        var info = (await _harness.Supervisor.ListHelpersAsync(CancellationToken.None)).Single(helper => helper.Network == network);

        (info.Available, info.AgeDays, info.AgeWarning).ShouldBe((true, ageDays, warning));
    }

    [Test]
    public void A_removal_mark_of_an_account_the_supervisor_did_not_know_has_its_network_and_is_dropped_when_taken_back()
    {
        var account = Guid.NewGuid();

        _harness.Supervisor.BeginRemoval(account, HelperNetwork.Signal);
        _harness.Supervisor.Snapshot().Single().Network.ShouldBe(HelperNetwork.Signal);
        _harness.Supervisor.EndRemoval(account);

        _harness.Supervisor.Snapshot().ShouldBeEmpty();
    }

    [Test]
    public async Task A_restart_of_an_account_being_removed_is_refused()
    {
        var (account, _, _) = await _harness.SeedAsync();
        _harness.Supervisor.BeginRemoval(account, HelperNetwork.WhatsApp);

        _harness.Supervisor.Restart(account).ShouldBe(RestartHelperResult.UnknownAccount);
    }

    private LinkedDeviceAccountSession Session(ISourceAccountRepository? accounts = null) =>
        new(accounts ?? new SourceAccountRepository(TestDatabase.CreateContext()), _harness.Supervisor, _harness.Lock, _linking);

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (!condition())
        {
            if (DateTime.UtcNow >= deadline)
            {
                throw new TimeoutException("The condition did not hold in time.");
            }

            await Task.Delay(20);
        }
    }

    private static async Task MarkNeedsSignInAsync(Guid account)
    {
        await using var context = TestDatabase.CreateContext();
        await context.SourceAccounts.Where(row => row.Id == account)
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.NeedsSignIn, true).SetProperty(row => row.LastError, SourceAccountErrors.SignInRequired));
    }

    private static FakeHelper SignalFake(string state)
    {
        var helper = new FakeHelper(FakeHelper.DefaultHello.Replace("\"whatsapp\"", "\"signal\""));
        var respond = helper.Respond;
        helper.Respond = line => FakeHelper.TypeOf(line) == "status" ? ["{\"t\":\"state\",\"state\":\"" + state + "\"}"] : respond(line);
        return helper;
    }

    private static FakeHelper LinkingHelper()
    {
        var helper = new FakeHelper();
        var respond = helper.Respond;
        helper.Respond = line => FakeHelper.TypeOf(line) switch
        {
            "start" => ["{\"t\":\"state\",\"state\":\"notLinked\"}"],
            "link" => [LinkingStep],
            "cancelLink" => ["{\"t\":\"linkFailed\",\"reason\":\"cancelled\"}"],
            _ => respond(line),
        };
        return helper;
    }
}
