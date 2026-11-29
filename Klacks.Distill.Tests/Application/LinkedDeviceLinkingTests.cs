// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Concurrency;
using Klacks.Distill.Api.Infrastructure.LinkedDevices;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Tests.Infrastructure;
using Klacks.Distill.Tests.Integration;
using Klacks.Distill.Tests.LinkedDevices;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The link flow against the real supervisor and the in-process fake on the test database: a new link creates the account and hands
/// the running helper to the supervisor; a duplicate, a business account, an expiry, a cancel and a refused re-link each end with
/// their reason, unlink the new device where it was linked, and delete the new store folder; a re-link replaces the secret and the
/// old store folder, ends an old helper that still runs, and lets the supervisor start the helper again after a logout without a
/// restart of Distill. While a link is pending the supervisor starts no helper of its own for that account and the linking helper's
/// messages are refused. Expiries are measured with the fake clock.
/// </summary>
[TestFixture]
public class LinkedDeviceLinkingTests
{
    private const string Step = "{\"t\":\"linkStep\",\"display\":\"qr\",\"data\":\"qr-secret-data-9f2a\",\"expiresUtc\":\"2026-11-28T09:01:00Z\"}";
    private const string LoggedOut = "{\"t\":\"state\",\"state\":\"loggedOut\"}";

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
        _harness.Fakes.Create = _ => LinkingHelper();
        _linking = new LinkedDeviceLinking(
            _harness.ScopeFactory, _harness.Supervisor, _store, _harness.Protector, new MailboxCreationLock(), _harness.Lock, _harness.Clock,
            new CapturingLogger<LinkedDeviceLinking>(_harness.Logs));
    }

    [TearDown]
    public async Task TearDown()
    {
        await _linking.EndAllAsync();
        await _harness.DisposeAsync();
    }

    [Test]
    public async Task A_new_link_shows_its_step_then_creates_the_account_and_hands_the_helper_to_the_supervisor()
    {
        var started = await _linking.StartAsync(Input(), CancellationToken.None);
        started.Result.ShouldBe(StartLinkResult.Started);
        var link = started.LinkId!.Value;
        var fake = _harness.Fakes.Last;
        await fake.WaitForTypeAsync("link");
        await WaitForPhaseAsync(link, LinkPhase.Step);
        var step = await _linking.GetAsync(link);
        (step!.Display, step.LinkData).ShouldBe((LinkMethod.Qr, "qr-secret-data-9f2a"));

        await fake.SendAsync(OwnerLinked);
        await WaitForPhaseAsync(link, LinkPhase.Done);

        var done = await _linking.GetAsync(link);
        (done!.Renewed, done.LinkData).ShouldBe((false, null));
        var account = await _harness.AccountAsync(done.AccountId!.Value);
        (account.Kind, account.AuthKind, account.ExternalUserId, account.UserName, account.ProcessingMode, account.NotifyPreviewEnabled)
            .ShouldBe((SourceKind.WhatsApp, SourceAuthKind.LinkedDevice, LinkedDeviceTestData.SelfKey, "Owner (…42)", SourceProcessingMode.NotifyOnly, true));
        LinkedDeviceStoredSecret.TryParse(_harness.Protector.Unprotect(account.ProtectedSecret), out var secret).ShouldBeTrue();
        secret!.LinkId.ShouldBe(link);
        _harness.Folders.Exists(account.Id, link).ShouldBeTrue();
        _harness.Supervisor.Snapshot().Single(item => item.AccountId == account.Id).Running.ShouldBeTrue();
        (await fake.WaitForTypeAsync("connect")).ShouldContain("\"stay\"");
        _harness.Fakes.Started.Count.ShouldBe(1);
    }

    [Test]
    public async Task A_second_link_while_one_is_pending_is_refused()
    {
        (await _linking.StartAsync(Input(), CancellationToken.None)).Result.ShouldBe(StartLinkResult.Started);

        (await _linking.StartAsync(Input(), CancellationToken.None)).Result.ShouldBe(StartLinkResult.LinkPending);
        _harness.Fakes.Started.Count.ShouldBe(1);
    }

    [Test]
    public async Task A_link_of_an_account_that_exists_already_unlinks_the_new_device_and_fails_as_already_linked()
    {
        await _harness.SeedAsync();
        var link = (await _linking.StartAsync(Input(), CancellationToken.None)).LinkId!.Value;
        var fake = _harness.Fakes.Last;
        await fake.WaitForTypeAsync("link");

        await fake.SendAsync(OwnerLinked);
        await WaitForPhaseAsync(link, LinkPhase.Failed);

        (await _linking.GetAsync(link))!.Reason.ShouldBe(LinkFailureReason.AlreadyLinked);
        await fake.WaitForTypeAsync("unlink");
        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.CountAsync()).ShouldBe(1);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task A_link_whose_result_cannot_be_stored_unlinks_the_new_device_and_fails_as_helper_failed(bool relink)
    {
        Guid link;
        Guid account;
        if (relink)
        {
            (account, _, _) = await _harness.SeedAsync();
            await MarkNeedsSignInAsync(account, true);
            link = (await _linking.StartRelinkAsync(account, new RelinkInput { Method = LinkMethod.Qr }, CancellationToken.None)).LinkId!.Value;
        }
        else
        {
            link = (await _linking.StartAsync(Input(), CancellationToken.None)).LinkId!.Value;
            account = _store.Find(link)!.AccountId;
        }

        var fake = _harness.Fakes.Last;
        await fake.WaitForTypeAsync("link");
        _harness.Outage.Down = true;

        await fake.SendAsync(OwnerLinked);
        await WaitForPhaseAsync(link, LinkPhase.Failed);
        await WaitUntilEndedAsync(link);
        _harness.Outage.Down = false;

        (await _linking.GetAsync(link))!.Reason.ShouldBe(LinkFailureReason.HelperFailed);
        await fake.WaitForTypeAsync("unlink");
        fake.Process.Disposed.ShouldBeTrue();
        _harness.Folders.Exists(account, link).ShouldBeFalse();
    }

    [Test]
    public async Task A_business_account_fails_with_its_reason_and_its_folder_is_deleted()
    {
        var started = await _linking.StartAsync(Input(), CancellationToken.None);
        var fake = _harness.Fakes.Last;
        await fake.WaitForTypeAsync("link");
        var folder = Path.GetDirectoryName(_harness.Fakes.Started[0].Request.WorkingDirectory + Path.DirectorySeparatorChar)!;

        await fake.SendAsync("{\"t\":\"linkFailed\",\"reason\":\"businessAccount\"}");
        await WaitForPhaseAsync(started.LinkId!.Value, LinkPhase.Failed);
        await WaitUntilEndedAsync(started.LinkId.Value);

        (await _linking.GetAsync(started.LinkId.Value))!.Reason.ShouldBe(LinkFailureReason.BusinessAccount);
        Directory.Exists(folder).ShouldBeFalse();
    }

    [Test]
    public async Task A_link_expires_after_its_fake_time_and_is_gone_a_minute_later()
    {
        var link = (await _linking.StartAsync(Input(), CancellationToken.None)).LinkId!.Value;

        _harness.Clock.Advance(TimeSpan.FromSeconds(LinkedDeviceDefaults.LinkExpiryWhatsAppSeconds - 1));
        (await _linking.GetAsync(link))!.Phase.ShouldNotBe(LinkPhase.Failed);
        _harness.Clock.Advance(TimeSpan.FromSeconds(1));
        var expired = await _linking.GetAsync(link);
        (expired!.Phase, expired.Reason, expired.LinkData).ShouldBe((LinkPhase.Failed, LinkFailureReason.Expired, null));
        _harness.Fakes.Last.Process.Disposed.ShouldBeTrue();

        _harness.Clock.Advance(TimeSpan.FromSeconds(LinkedDeviceDefaults.FinishedLinkKeepSeconds));
        await _linking.SweepAsync();
        (await _linking.GetAsync(link)).ShouldBeNull();
    }

    [Test]
    public async Task A_signal_link_expires_after_its_own_fake_time()
    {
        _harness.Fakes.Create = _ =>
        {
            var helper = new FakeHelper(FakeHelper.DefaultHello.Replace("\"whatsapp\"", "\"signal\""));
            var respond = helper.Respond;
            helper.Respond = line => FakeHelper.TypeOf(line) == "start" ? ["{\"t\":\"state\",\"state\":\"notLinked\"}"] : respond(line);
            return helper;
        };
        var link = (await _linking.StartAsync(new StartLinkInput { Network = HelperNetwork.Signal, Method = LinkMethod.Qr }, CancellationToken.None)).LinkId!.Value;

        _harness.Clock.Advance(TimeSpan.FromSeconds(LinkedDeviceDefaults.LinkExpirySignalSeconds - 1));
        (await _linking.GetAsync(link))!.Phase.ShouldNotBe(LinkPhase.Failed);
        _harness.Clock.Advance(TimeSpan.FromSeconds(1));
        (await _linking.GetAsync(link))!.Reason.ShouldBe(LinkFailureReason.Expired);
    }

    [Test]
    public async Task Cancel_sends_cancel_link_and_ends_as_cancelled()
    {
        var link = (await _linking.StartAsync(Input(), CancellationToken.None)).LinkId!.Value;
        await _harness.Fakes.Last.WaitForTypeAsync("link");

        (await _linking.CancelAsync(link)).ShouldBeTrue();

        await _harness.Fakes.Last.WaitForTypeAsync("cancelLink");
        (await _linking.GetAsync(link))!.Reason.ShouldBe(LinkFailureReason.Cancelled);
        (await _linking.CancelAsync(Guid.NewGuid())).ShouldBeFalse();
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task A_cancelled_link_leaves_no_empty_account_folder_behind(bool relink)
    {
        Guid link;
        Guid account;
        if (relink)
        {
            (account, _, _) = await _harness.SeedAsync(createFolder: false);
            await MarkNeedsSignInAsync(account, true);
            link = (await _linking.StartRelinkAsync(account, new RelinkInput { Method = LinkMethod.Qr }, CancellationToken.None)).LinkId!.Value;
        }
        else
        {
            link = (await _linking.StartAsync(Input(), CancellationToken.None)).LinkId!.Value;
            account = _store.Find(link)!.AccountId;
        }

        await _harness.Fakes.Last.WaitForTypeAsync("link");
        var accountFolder = Path.GetDirectoryName(Path.GetDirectoryName(_harness.Folders.StorePathOf(account, link)))!;
        Directory.Exists(accountFolder).ShouldBeTrue();

        (await _linking.CancelAsync(link)).ShouldBeTrue();

        Directory.Exists(accountFolder).ShouldBeFalse();
    }

    [Test]
    public async Task A_cancelled_relink_keeps_the_account_folder_with_its_old_store()
    {
        var (account, oldLink, _) = await _harness.SeedAsync();
        await MarkNeedsSignInAsync(account, true);
        var link = (await _linking.StartRelinkAsync(account, new RelinkInput { Method = LinkMethod.Qr }, CancellationToken.None)).LinkId!.Value;
        await _harness.Fakes.Last.WaitForTypeAsync("link");

        (await _linking.CancelAsync(link)).ShouldBeTrue();

        _harness.Folders.Exists(account, oldLink).ShouldBeTrue();
        _harness.Folders.Exists(account, link).ShouldBeFalse();
    }

    [TestCase(HelperNetwork.WhatsApp, LinkMethod.Code, null, true)]
    [TestCase(HelperNetwork.WhatsApp, LinkMethod.Code, "0790000042", true)]
    [TestCase(HelperNetwork.WhatsApp, LinkMethod.Code, "+41790000042\n", true)]
    [TestCase(HelperNetwork.WhatsApp, LinkMethod.Qr, null, false)]
    [TestCase(HelperNetwork.WhatsApp, LinkMethod.Qr, "+41790000042", true)]
    [TestCase(HelperNetwork.Signal, LinkMethod.Code, "+41790000042", true)]
    public async Task A_malformed_start_is_refused_before_any_helper_starts(HelperNetwork network, LinkMethod method, string? phone, bool confirmed)
    {
        var input = new StartLinkInput { Network = network, Method = method, Phone = phone, NotBusinessConfirmed = confirmed };

        (await _linking.StartAsync(input, CancellationToken.None)).Result.ShouldBe(StartLinkResult.Invalid);
        _harness.Fakes.Started.ShouldBeEmpty();
        _store.All().ShouldBeEmpty();
    }

    [TestCase("  ​ ", null)]
    [TestCase(null, "nope")]
    public async Task A_display_name_that_cleans_to_nothing_or_an_unknown_icon_is_refused(string? displayName, string? iconKey)
    {
        var input = Input() with { DisplayName = displayName, IconKey = iconKey };

        (await _linking.StartAsync(input, CancellationToken.None)).Result.ShouldBe(StartLinkResult.Invalid);
        _harness.Fakes.Started.ShouldBeEmpty();
    }

    [Test]
    public async Task A_missing_helper_answers_helper_unavailable_with_its_reason()
    {
        _harness.Options.WhatsApp.Path = null;

        var outcome = await _linking.StartAsync(Input(), CancellationToken.None);

        (outcome.Result, outcome.HelperReason).ShouldBe((StartLinkResult.HelperUnavailable, HelperUnavailableReason.NotConfigured));
        _store.All().ShouldBeEmpty();
    }

    [TestCase("missing")]
    [TestCase("wrongNetwork")]
    [TestCase("startFails")]
    public async Task A_link_start_that_finds_no_usable_helper_leaves_no_session_entry_behind(string failure)
    {
        switch (failure)
        {
            case "missing":
                _harness.Options.WhatsApp.Path = null;
                break;
            case "wrongNetwork":
                _harness.Fakes.Create = _ => new FakeHelper(FakeHelper.DefaultHello.Replace("\"whatsapp\"", "\"signal\""));
                break;
            default:
                _harness.Fakes.OnStart = _ => throw new IOException("start failed");
                break;
        }

        (await _linking.StartAsync(Input(), CancellationToken.None)).Result.ShouldBe(StartLinkResult.HelperUnavailable);

        _harness.Supervisor.Snapshot().ShouldBeEmpty();
    }

    [Test]
    public async Task A_failed_relink_of_an_account_a_link_created_keeps_its_session_entry()
    {
        _harness.Fakes.Create = index => index == 0
            ? LinkingHelper()
            : new FakeHelper(FakeHelper.DefaultHello.Replace("\"whatsapp\"", "\"signal\""));
        var link = (await _linking.StartAsync(Input(), CancellationToken.None)).LinkId!.Value;
        await _harness.Fakes.Last.SendAsync(OwnerLinked);
        await WaitForPhaseAsync(link, LinkPhase.Done);
        var account = (await _linking.GetAsync(link))!.AccountId!.Value;
        await MarkNeedsSignInAsync(account, true);
        await _harness.TickAsync();
        await _harness.Supervisor.WhenSessionEndedAsync(account).WaitAsync(TimeSpan.FromSeconds(10));

        (await _linking.StartRelinkAsync(account, new RelinkInput { Method = LinkMethod.Qr }, CancellationToken.None)).Result
            .ShouldBe(StartLinkResult.HelperUnavailable);

        _harness.Supervisor.Snapshot().Select(item => item.AccountId).ShouldContain(account);
    }

    [Test]
    public async Task A_relink_replaces_the_secret_and_the_old_store_and_keeps_the_account()
    {
        var (account, oldLink, _) = await _harness.SeedAsync();
        await using (var context = TestDatabase.CreateContext())
        {
            await context.SourceAccounts.Where(row => row.Id == account)
                .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.NeedsSignIn, true).SetProperty(row => row.LastError, SourceAccountErrors.SignInRequired));
        }

        var started = await _linking.StartRelinkAsync(account, new RelinkInput { Method = LinkMethod.Qr }, CancellationToken.None);
        var link = started.LinkId!.Value;
        await _harness.Fakes.Last.SendAsync(OwnerLinked);
        await WaitForPhaseAsync(link, LinkPhase.Done);

        (await _linking.GetAsync(link))!.Renewed.ShouldBe(true);
        var stored = await _harness.AccountAsync(account);
        (stored.NeedsSignIn, stored.LastError).ShouldBe((false, null));
        LinkedDeviceStoredSecret.TryParse(_harness.Protector.Unprotect(stored.ProtectedSecret), out var secret).ShouldBeTrue();
        secret!.LinkId.ShouldBe(link);
        _harness.Folders.Exists(account, oldLink).ShouldBeFalse();
        _harness.Folders.Exists(account, link).ShouldBeTrue();
    }

    [Test]
    public async Task A_relink_with_another_whatsapp_account_unlinks_it_and_fails_as_wrong_account()
    {
        var (account, oldLink, _) = await _harness.SeedAsync();
        await MarkNeedsSignInAsync(account, true);

        var link = (await _linking.StartRelinkAsync(account, new RelinkInput { Method = LinkMethod.Qr }, CancellationToken.None)).LinkId!.Value;
        await _harness.Fakes.Last.SendAsync("{\"t\":\"linked\",\"self\":{\"key\":\"" + LinkedDeviceTestData.AnnaKey + "\",\"name\":\"Anna\",\"phoneLast2\":\"11\"}}");
        await WaitForPhaseAsync(link, LinkPhase.Failed);
        await WaitUntilEndedAsync(link);

        (await _linking.GetAsync(link))!.Reason.ShouldBe(LinkFailureReason.WrongAccount);
        await _harness.Fakes.Last.WaitForTypeAsync("unlink");
        _harness.Folders.Exists(account, oldLink).ShouldBeTrue();
        _harness.Folders.Exists(account, link).ShouldBeFalse();
    }

    [Test]
    public async Task A_relink_of_an_account_that_is_still_linked_is_refused()
    {
        var (account, _, _) = await _harness.SeedAsync();

        (await _linking.StartRelinkAsync(account, new RelinkInput { Method = LinkMethod.Qr }, CancellationToken.None)).Result
            .ShouldBe(StartLinkResult.StillLinked);
        (await _linking.StartRelinkAsync(Guid.NewGuid(), new RelinkInput { Method = LinkMethod.Qr }, CancellationToken.None)).Result
            .ShouldBe(StartLinkResult.UnknownAccount);
    }

    [Test]
    public async Task A_relink_of_an_account_being_removed_is_refused_as_unknown_before_any_helper_starts()
    {
        var (account, _, _) = await _harness.SeedAsync();
        await MarkNeedsSignInAsync(account, true);
        _harness.Supervisor.BeginRemoval(account, HelperNetwork.WhatsApp);

        (await _linking.StartRelinkAsync(account, new RelinkInput { Method = LinkMethod.Qr }, CancellationToken.None)).Result
            .ShouldBe(StartLinkResult.UnknownAccount);

        _harness.Fakes.Started.ShouldBeEmpty();
        _store.All().ShouldBeEmpty();
        (await _linking.StartAsync(Input(), CancellationToken.None)).Result.ShouldBe(StartLinkResult.Started);
    }

    [Test]
    public async Task After_a_logout_a_relink_lets_the_supervisor_start_the_helper_again_without_a_restart_of_distill()
    {
        var (account, _, _) = await _harness.SeedAsync();
        _harness.Fakes.Create = index => index == 0 ? AnsweringStartWith(LoggedOut) : LinkingHelper();
        await _harness.TickAsync();
        await _harness.TickAsync();
        (await _harness.AccountAsync(account)).NeedsSignIn.ShouldBeTrue();
        _harness.Fakes.Started[0].Helper.Process.Disposed.ShouldBeTrue();

        var link = (await _linking.StartRelinkAsync(account, new RelinkInput { Method = LinkMethod.Qr }, CancellationToken.None)).LinkId!.Value;
        var adopted = _harness.Fakes.Last;
        await adopted.SendAsync(OwnerLinked);
        await WaitForPhaseAsync(link, LinkPhase.Done);
        _harness.Supervisor.Snapshot().Single(item => item.AccountId == account).Running.ShouldBeTrue();

        adopted.Exit();
        await _harness.Supervisor.WhenSessionEndedAsync(account).WaitAsync(TimeSpan.FromSeconds(10));
        await _harness.Supervisor.WhenBackgroundDoneAsync();
        _harness.Clock.Advance(TimeSpan.FromSeconds(LinkedDeviceDefaults.RestartBackoffFirstSeconds));
        await _harness.TickAsync();

        _harness.Fakes.Started.Count.ShouldBe(3);
        _harness.Fakes.Started[2].Request.WorkingDirectory.ShouldBe(Path.GetDirectoryName(_harness.Folders.StorePathOf(account, link)));
        var stored = await _harness.AccountAsync(account);
        (stored.NeedsSignIn, stored.LastError).ShouldBe((false, null));
    }

    [Test]
    public async Task A_tick_while_a_relink_is_pending_starts_no_helper_of_its_own_for_that_account()
    {
        var (account, _, _) = await _harness.SeedAsync();
        await MarkNeedsSignInAsync(account, true);
        (await _linking.StartRelinkAsync(account, new RelinkInput { Method = LinkMethod.Qr }, CancellationToken.None)).Result.ShouldBe(StartLinkResult.Started);
        await MarkNeedsSignInAsync(account, false);

        await _harness.TickAsync();

        _harness.Fakes.Started.Count.ShouldBe(1);
    }

    [Test]
    public async Task A_tick_while_a_new_link_is_pending_keeps_its_place_and_starts_no_second_helper_once_the_account_is_stored()
    {
        var link = (await _linking.StartAsync(Input(), CancellationToken.None)).LinkId!.Value;
        await _harness.Fakes.Last.WaitForTypeAsync("link");
        var account = Guid.ParseExact(Path.GetFileName(Path.GetDirectoryName(_harness.Fakes.Started[0].Request.WorkingDirectory))!, "N");
        await _harness.TickAsync();

        await using (var context = TestDatabase.CreateContext())
        {
            await new SourceAccountRepository(context).AddLinkedDeviceAsync(
                new SourceAccount
                {
                    Id = account, Kind = SourceKind.WhatsApp, AuthKind = SourceAuthKind.LinkedDevice, DisplayName = "WhatsApp", UserName = "Owner (…42)",
                    ProtectedSecret = _harness.Protector.Protect(LinkedDeviceStoredSecret.Create(new byte[LinkedDeviceStoredSecret.StoreKeyBytes], link).Serialize()),
                    IsEnabled = true, ProcessingMode = SourceProcessingMode.NotifyOnly, ExternalUserId = LinkedDeviceTestData.SelfKey,
                    CreatedUtc = SupervisorHarness.Now,
                },
                CancellationToken.None);
        }

        await _harness.TickAsync();

        _harness.Fakes.Started.Count.ShouldBe(1);
    }

    [Test]
    public async Task A_message_from_a_helper_that_is_still_linking_is_refused_as_account_gone_and_stores_nothing()
    {
        var (account, _, _) = await _harness.SeedAsync();
        await MarkNeedsSignInAsync(account, true);
        (await _linking.StartRelinkAsync(account, new RelinkInput { Method = LinkMethod.Qr }, CancellationToken.None)).Result.ShouldBe(StartLinkResult.Started);
        var fake = _harness.Fakes.Last;
        await fake.WaitForTypeAsync("link");

        await fake.SendAsync(HelperSessionTests.Line(1, "W1"));

        (await AnswerAsync(fake)).ShouldContain("accountGone");
        (await IntakeHarness.CountAsync()).ShouldBe((0, 0));
    }

    [Test]
    public async Task A_relink_ends_the_old_helper_of_the_account_that_still_runs()
    {
        var (account, _, _) = await _harness.SeedAsync();
        await _harness.TickAsync();
        var old = _harness.Fakes.Last;
        await MarkNeedsSignInAsync(account, true);

        var link = (await _linking.StartRelinkAsync(account, new RelinkInput { Method = LinkMethod.Qr }, CancellationToken.None)).LinkId!.Value;
        await _harness.Fakes.Last.SendAsync(OwnerLinked);
        await WaitForPhaseAsync(link, LinkPhase.Done);
        await _harness.Supervisor.WhenBackgroundDoneAsync();

        old.Process.Disposed.ShouldBeTrue();
        _harness.Supervisor.Snapshot().Single(item => item.AccountId == account).Running.ShouldBeTrue();
        _harness.Supervisor.WhenSessionEndedAsync(account).IsCompleted.ShouldBeFalse();
    }

    [Test]
    public async Task A_link_that_completes_while_its_account_is_being_removed_leaves_no_helper_running()
    {
        var (account, _, _) = await _harness.SeedAsync();
        await MarkNeedsSignInAsync(account, true);
        var link = (await _linking.StartRelinkAsync(account, new RelinkInput { Method = LinkMethod.Qr }, CancellationToken.None)).LinkId!.Value;
        var fake = _harness.Fakes.Last;
        _harness.Supervisor.BeginRemoval(account, HelperNetwork.WhatsApp);

        await fake.SendAsync(OwnerLinked);
        await WaitForPhaseAsync(link, LinkPhase.Done);

        fake.Process.Disposed.ShouldBeTrue();
        _harness.Supervisor.Snapshot().Single(item => item.AccountId == account).Running.ShouldBeFalse();
    }

    [Test]
    public async Task Pending_links_end_when_distill_stops()
    {
        var link = (await _linking.StartAsync(Input(), CancellationToken.None)).LinkId!.Value;
        var fake = _harness.Fakes.Last;
        await fake.WaitForTypeAsync("link");
        using var sweeper = new LinkedDeviceLinkSweeper(_linking, _harness.Clock, new CapturingLogger<LinkedDeviceLinkSweeper>(_harness.Logs));

        await sweeper.StopAsync(CancellationToken.None);

        fake.Process.Disposed.ShouldBeTrue();
        (await _linking.GetAsync(link))!.Phase.ShouldBe(LinkPhase.Failed);
    }

    [Test]
    [Platform(Include = "Win")]
    public async Task A_relink_whose_old_store_cannot_be_deleted_still_ends_linked_and_its_helper_and_store_outlive_the_link()
    {
        var (account, oldLink, _) = await _harness.SeedAsync();
        await MarkNeedsSignInAsync(account, true);
        var oldFolder = Path.GetDirectoryName(_harness.Folders.StorePathOf(account, oldLink))!;
        using var held = new FileStream(Path.Combine(oldFolder, HelperStoreFolders.StoreFileName), FileMode.Create, FileAccess.ReadWrite, FileShare.None);

        var link = (await _linking.StartRelinkAsync(account, new RelinkInput { Method = LinkMethod.Qr }, CancellationToken.None)).LinkId!.Value;
        await _harness.Fakes.Last.SendAsync(OwnerLinked);
        await WaitForPhaseAsync(link, LinkPhase.Done);
        _harness.Clock.Advance(TimeSpan.FromSeconds(LinkedDeviceDefaults.LinkExpiryWhatsAppSeconds));
        await _linking.SweepAsync();
        await _linking.EndAllAsync();

        (await _linking.GetAsync(link)).ShouldBeNull();
        _harness.Folders.Exists(account, link).ShouldBeTrue();
        _harness.Supervisor.Snapshot().Single(item => item.AccountId == account).Running.ShouldBeTrue();
        _harness.Fakes.Last.Process.Disposed.ShouldBeFalse();
    }

    private static StartLinkInput Input() => new() { Network = HelperNetwork.WhatsApp, Method = LinkMethod.Qr, NotBusinessConfirmed = true };

    private static FakeHelper LinkingHelper()
    {
        var helper = new FakeHelper();
        var respond = helper.Respond;
        helper.Respond = line => FakeHelper.TypeOf(line) switch
        {
            "start" => ["{\"t\":\"state\",\"state\":\"notLinked\"}"],
            "link" => [Step],
            "cancelLink" => ["{\"t\":\"linkFailed\",\"reason\":\"cancelled\"}"],
            _ => respond(line),
        };
        return helper;
    }

    private static FakeHelper AnsweringStartWith(string state)
    {
        var helper = new FakeHelper();
        var respond = helper.Respond;
        helper.Respond = line => FakeHelper.TypeOf(line) == "start" ? [state] : respond(line);
        return helper;
    }

    private static async Task MarkNeedsSignInAsync(Guid account, bool needsSignIn)
    {
        await using var context = TestDatabase.CreateContext();
        await context.SourceAccounts.Where(row => row.Id == account).ExecuteUpdateAsync(setters => setters.SetProperty(row => row.NeedsSignIn, needsSignIn));
    }

    private static async Task<string> AnswerAsync(FakeHelper fake)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < deadline)
        {
            if (fake.Received.FirstOrDefault(line => FakeHelper.TypeOf(line) is "ack" or "nack") is { } answer)
            {
                return answer;
            }

            await Task.Delay(20);
        }

        throw new TimeoutException("The line got neither ack nor nack.");
    }

    private async Task WaitUntilEndedAsync(Guid link)
    {
        var pending = _store.Find(link)!;
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (pending.Gate.CurrentCount == 0 && DateTime.UtcNow < deadline)
        {
            await Task.Delay(20);
        }

        pending.Gate.CurrentCount.ShouldBe(1);
    }

    private async Task WaitForPhaseAsync(Guid link, LinkPhase phase)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < deadline)
        {
            if ((await _linking.GetAsync(link))?.Phase == phase)
            {
                return;
            }

            await Task.Delay(20);
        }

        throw new TimeoutException($"The link did not reach {phase}.");
    }
}
