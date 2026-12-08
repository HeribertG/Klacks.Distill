// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.SetupPlaybooks;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Tests.Api;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The store holds at most one run. A decision checks and changes the run in one step and answers what it decided, so a run that is
/// replaced between a check and a change cannot be changed by mistake; without a run it is asked with null. A plain change is
/// skipped without a run. A run nobody moved for longer than the idle limit is gone (a tab closed in the middle of the guide never
/// ends its run): a start, a change and a decision count as moving it, a read does not.
/// </summary>
[TestFixture]
public class SetupPlaybookRunStoreTests
{
    private static readonly SetupPlaybookCatalogue Catalogue = new();
    private static readonly DateTimeOffset Start = new(2026, 12, 8, 9, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan IdleLimit = TimeSpan.FromMinutes(SetupPlaybookDefaults.RunIdleMinutes);

    [Test]
    public void A_decision_sees_the_run_and_its_change_stays()
    {
        var store = new SetupPlaybookRunStore(TimeProvider.System);
        store.Start(new SetupPlaybookRun(Catalogue.DefaultOf(SourceKind.Imap)));

        var answer = store.Decide(run =>
        {
            run!.SwitchTo(Catalogue.Get("mail-hostpoint"));
            return run.Playbook.Kind;
        });

        answer.ShouldBe(SourceKind.Imap);
        store.Read(run => run!.Playbook.Key).ShouldBe("mail-hostpoint");
    }

    [Test]
    public void A_decision_is_asked_with_null_when_there_is_no_run()
    {
        var store = new SetupPlaybookRunStore(TimeProvider.System);

        store.Decide(run => run is null).ShouldBeTrue();
        store.Read(run => run).ShouldBeNull();
    }

    [Test]
    public void A_run_nobody_moved_for_longer_than_the_idle_limit_is_gone()
    {
        var time = new AdjustableTimeProvider(Start);
        var store = new SetupPlaybookRunStore(time);
        store.Start(new SetupPlaybookRun(Catalogue.DefaultOf(SourceKind.Imap)));

        time.Advance(IdleLimit);
        store.Read(run => run is not null).ShouldBeTrue();

        time.Advance(TimeSpan.FromSeconds(1));

        store.Read(run => run).ShouldBeNull();
        store.Decide(run => run is null).ShouldBeTrue();
        var called = false;
        store.Change(_ => { called = true; });
        called.ShouldBeFalse();
    }

    [Test]
    public void A_change_and_a_decision_keep_the_run_alive_and_a_read_does_not()
    {
        var time = new AdjustableTimeProvider(Start);
        var store = new SetupPlaybookRunStore(time);
        store.Start(new SetupPlaybookRun(Catalogue.DefaultOf(SourceKind.Imap)));

        time.Advance(IdleLimit);
        store.Change(run => run.Signal(SetupSignalKind.ProviderRecognised));
        time.Advance(IdleLimit);
        store.Decide(run => run is not null).ShouldBeTrue();
        time.Advance(IdleLimit);
        store.Read(run => run is not null).ShouldBeTrue();

        time.Advance(TimeSpan.FromSeconds(1));

        store.Read(run => run).ShouldBeNull();
    }

    [Test]
    public void A_new_start_after_the_idle_limit_is_a_live_run()
    {
        var time = new AdjustableTimeProvider(Start);
        var store = new SetupPlaybookRunStore(time);
        store.Start(new SetupPlaybookRun(Catalogue.DefaultOf(SourceKind.Imap)));
        time.Advance(IdleLimit + IdleLimit);

        store.Start(new SetupPlaybookRun(Catalogue.DefaultOf(SourceKind.Slack)));

        store.Read(run => run!.Playbook.Kind).ShouldBe(SourceKind.Slack);
    }

    [Test]
    public void A_change_is_skipped_when_there_is_no_run()
    {
        var store = new SetupPlaybookRunStore(TimeProvider.System);
        var called = false;

        store.Change(_ => { called = true; });

        called.ShouldBeFalse();
    }
}
