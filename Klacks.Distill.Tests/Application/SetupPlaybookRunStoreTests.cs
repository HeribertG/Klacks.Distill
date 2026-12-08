// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.SetupPlaybooks;
using Klacks.Distill.Api.Domain.Enums;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The store holds at most one run. A decision checks and changes the run in one step and answers what it decided, so a run that is
/// replaced between a check and a change cannot be changed by mistake; without a run it is asked with null. A plain change is
/// skipped without a run.
/// </summary>
[TestFixture]
public class SetupPlaybookRunStoreTests
{
    private static readonly SetupPlaybookCatalogue Catalogue = new();

    [Test]
    public void A_decision_sees_the_run_and_its_change_stays()
    {
        var store = new SetupPlaybookRunStore();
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
        var store = new SetupPlaybookRunStore();

        store.Decide(run => run is null).ShouldBeTrue();
        store.Read(run => run).ShouldBeNull();
    }

    [Test]
    public void A_change_is_skipped_when_there_is_no_run()
    {
        var store = new SetupPlaybookRunStore();
        var called = false;

        store.Change(_ => { called = true; });

        called.ShouldBeFalse();
    }
}
