// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Application.SetupPlaybooks;
using Klacks.Distill.Api.Domain.Enums;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// What the dialogs report to the run: the address proposal chooses the mail playbook and goes to the place after the address, a
/// saved account, a shown code, a finished sign-in and a green connection test end their steps, and every failure is counted with its
/// error code. Without a run nothing is recorded; an account of another kind than the run's does not move it, and a connection test
/// moves and counts only in a mail run (no other playbook has a step or a stumble for it).
/// </summary>
[TestFixture]
public class SetupPlaybookRecorderTests
{
    private static readonly SetupPlaybookCatalogue Catalogue = new();

    private SetupPlaybookRunStore _store = null!;
    private SetupPlaybookRecorder _recorder = null!;

    [SetUp]
    public void SetUp()
    {
        _store = new SetupPlaybookRunStore(TimeProvider.System);
        _recorder = new SetupPlaybookRecorder(_store, new SetupPlaybookChooser(Catalogue), Catalogue);
    }

    private static MailboxProposal Proposal(string address) => MailboxSettingsProposer.Propose(address, microsoftSignInConfigured: true)!;

    private void StartMail() => _store.Start(new SetupPlaybookRun(Catalogue.DefaultOf(SourceKind.Imap)));

    private string? Key() => _store.Read(run => run?.Playbook.Key);

    private string? StepId() => _store.Read(run => run?.Step?.Id);

    [Test]
    public void Without_a_run_nothing_is_recorded_and_nothing_fails()
    {
        _recorder.ProviderRecognised(Proposal("anna@gmail.com"));
        _recorder.AccountSaved(SourceKind.Imap);
        _recorder.MailboxSaved(Guid.NewGuid());
        _recorder.ConnectionTested(Guid.NewGuid(), SourceConnectionTestResult.Failure(SourceConnectionTestKind.Failed));
        _recorder.MicrosoftStarted(StartMicrosoftSignInResult.Started);
        _recorder.MicrosoftCompleted(CompleteMicrosoftSignInResult.Completed);
        _recorder.LinkStarted(StartLinkResult.Started);
        _recorder.LinkPolled(Guid.NewGuid(), LinkPhase.Done, null);

        Key().ShouldBeNull();
    }

    [TestCase(SourceKind.WhatsApp)]
    [TestCase(SourceKind.Signal)]
    [TestCase(SourceKind.Slack)]
    public void A_connection_test_moves_and_counts_only_in_a_mail_run(SourceKind kind)
    {
        _store.Start(new SetupPlaybookRun(Catalogue.DefaultOf(kind)));
        _recorder.LinkStarted(StartLinkResult.Started);
        var step = StepId();

        _recorder.ConnectionTested(Guid.NewGuid(), SourceConnectionTestResult.ConnectedWithoutCount());
        _recorder.ConnectionTested(Guid.NewGuid(), SourceConnectionTestResult.Failure(SourceConnectionTestKind.AuthenticationFailed));

        StepId().ShouldBe(step);
        _store.Read(run => run!.Finished).ShouldBeFalse();
        _store.Read(run => run!.RecentErrorCodes.Count).ShouldBe(0);
    }

    [Test]
    public void The_test_of_a_mailbox_that_was_not_saved_in_this_run_neither_moves_nor_counts()
    {
        StartMail();
        _recorder.ProviderRecognised(Proposal("anna@gmail.com"));
        _recorder.MailboxSaved(Guid.NewGuid());
        StepId().ShouldBe("check");

        _recorder.ConnectionTested(Guid.NewGuid(), SourceConnectionTestResult.ConnectedWithoutCount());
        _recorder.ConnectionTested(Guid.NewGuid(), SourceConnectionTestResult.Failure(SourceConnectionTestKind.AuthenticationFailed));

        StepId().ShouldBe("check");
        _store.Read(run => run!.Finished).ShouldBeFalse();
        _store.Read(run => run!.RecentErrorCodes.Count).ShouldBe(0);
    }

    [Test]
    public void A_saved_mailbox_is_awaited_and_its_green_test_finishes_the_run()
    {
        StartMail();
        var mailbox = Guid.NewGuid();
        _recorder.ProviderRecognised(Proposal("anna@gmail.com"));
        _store.Read(run => run!.AwaitsCheck).ShouldBeFalse();

        _recorder.MailboxSaved(mailbox);

        _store.Read(run => run!.AwaitsCheck).ShouldBeTrue();
        _recorder.ConnectionTested(mailbox, SourceConnectionTestResult.ConnectedWithoutCount());
        _store.Read(run => run!.Finished).ShouldBeTrue();
        _store.Read(run => run!.AwaitsCheck).ShouldBeFalse();
    }

    [Test]
    public void The_green_test_of_the_saved_mailbox_finishes_the_run_after_hostpoint_was_picked_at_the_check()
    {
        StartMail();
        var mailbox = Guid.NewGuid();
        _recorder.ProviderRecognised(Proposal("anna@example.org"));
        _recorder.MailboxSaved(mailbox);
        _store.Change(run => run.SwitchTo(Catalogue.Get("mail-hostpoint")));
        StepId().ShouldBe("sign-in");

        _recorder.ConnectionTested(mailbox, SourceConnectionTestResult.ConnectedWithoutCount());

        _store.Read(run => run!.Finished).ShouldBeTrue();
    }

    [Test]
    public void The_green_test_of_the_saved_mailbox_finishes_the_run_after_the_address_was_entered_again()
    {
        StartMail();
        var mailbox = Guid.NewGuid();
        _recorder.ProviderRecognised(Proposal("anna@gmail.com"));
        _recorder.MailboxSaved(mailbox);
        _recorder.ProviderRecognised(Proposal("anna@gmail.com"));
        StepId().ShouldBe("sign-in");

        _recorder.ConnectionTested(mailbox, SourceConnectionTestResult.ConnectedWithoutCount());

        _store.Read(run => run!.Finished).ShouldBeTrue();
    }

    [Test]
    public void The_green_test_of_the_saved_mailbox_finishes_the_run_after_a_microsoft_sign_in_was_started_in_it()
    {
        StartMail();
        var mailbox = Guid.NewGuid();
        _recorder.ProviderRecognised(Proposal("anna@gmail.com"));
        _recorder.MailboxSaved(mailbox);
        _recorder.MicrosoftStarted(StartMicrosoftSignInResult.Started);
        Key().ShouldBe("mail-microsoft");

        _recorder.ConnectionTested(mailbox, SourceConnectionTestResult.ConnectedWithoutCount());

        _store.Read(run => run!.Finished).ShouldBeTrue();
    }

    [TestCase(true)]
    [TestCase(false)]
    public void Either_of_two_mailboxes_saved_in_the_run_finishes_it(bool theFirst)
    {
        StartMail();
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        _recorder.ProviderRecognised(Proposal("anna@gmail.com"));
        _recorder.MailboxSaved(first);
        _recorder.ConnectionTested(first, SourceConnectionTestResult.Failure(SourceConnectionTestKind.AuthenticationFailed));
        _recorder.ProviderRecognised(Proposal("anna@gmail.com"));
        _recorder.MailboxSaved(second);
        _recorder.ConnectionTested(second, SourceConnectionTestResult.Failure(SourceConnectionTestKind.AuthenticationFailed));
        _store.Read(run => run!.Finished).ShouldBeFalse();

        _recorder.ConnectionTested(theFirst ? first : second, SourceConnectionTestResult.ConnectedWithoutCount());

        _store.Read(run => run!.Finished).ShouldBeTrue();
    }

    [Test]
    public void A_finished_mail_run_is_not_moved_again_by_a_dialog_opened_afterwards()
    {
        StartMail();
        var mailbox = Guid.NewGuid();
        _recorder.ProviderRecognised(Proposal("anna@example.org"));
        _recorder.MailboxSaved(mailbox);
        _recorder.ConnectionTested(mailbox, SourceConnectionTestResult.ConnectedWithoutCount());

        _recorder.ProviderRecognised(Proposal("anna@gmail.com"));
        _recorder.MicrosoftStarted(StartMicrosoftSignInResult.Started);
        _recorder.MailboxSaved(Guid.NewGuid());

        _store.Read(run => run!.Finished).ShouldBeTrue();
        _store.Read(run => run!.AwaitsCheck).ShouldBeFalse();
        Key().ShouldBe("mail-generic");
        Catalogue.OfferedTo(_store.Read(run => run!)).ShouldBeEmpty();
    }

    [Test]
    public void A_microsoft_sign_in_completed_in_a_run_that_holds_a_failed_mailbox_finishes_it_and_nothing_is_awaited()
    {
        StartMail();
        var mailbox = Guid.NewGuid();
        _recorder.ProviderRecognised(Proposal("anna@gmail.com"));
        _recorder.MailboxSaved(mailbox);
        _recorder.ConnectionTested(mailbox, SourceConnectionTestResult.Failure(SourceConnectionTestKind.AuthenticationFailed));
        _recorder.MicrosoftStarted(StartMicrosoftSignInResult.Started);

        _recorder.MicrosoftCompleted(CompleteMicrosoftSignInResult.Completed);

        _store.Read(run => run!.Finished).ShouldBeTrue();
        _store.Read(run => run!.AwaitsCheck).ShouldBeFalse();
    }

    [Test]
    public void A_removed_mailbox_is_no_longer_awaited_and_the_run_stays_where_it_is()
    {
        StartMail();
        var mailbox = Guid.NewGuid();
        _recorder.ProviderRecognised(Proposal("anna@gmail.com"));
        _recorder.MailboxSaved(mailbox);
        _recorder.ConnectionTested(mailbox, SourceConnectionTestResult.Failure(SourceConnectionTestKind.ServerUnreachable));

        _recorder.AccountRemoved(Guid.NewGuid());
        _store.Read(run => run!.AwaitsCheck).ShouldBeTrue();

        _recorder.AccountRemoved(mailbox);

        _store.Read(run => run!.AwaitsCheck).ShouldBeFalse();
        StepId().ShouldBe("check");
    }

    [Test]
    public void A_saved_mailbox_does_not_touch_the_run_of_another_kind()
    {
        _store.Start(new SetupPlaybookRun(Catalogue.DefaultOf(SourceKind.Slack)));

        _recorder.MailboxSaved(Guid.NewGuid());

        StepId().ShouldBe("connect");
        _store.Read(run => run!.AwaitsCheck).ShouldBeFalse();
    }

    [Test]
    public void A_gmail_address_chooses_the_gmail_playbook_and_moves_to_the_password()
    {
        StartMail();

        _recorder.ProviderRecognised(Proposal("anna@gmail.com"));

        Key().ShouldBe("mail-gmail");
        StepId().ShouldBe("sign-in");
    }

    [Test]
    public void A_hotmail_address_goes_straight_to_the_microsoft_sign_in_without_a_password_step()
    {
        StartMail();

        _recorder.ProviderRecognised(Proposal("anna@hotmail.com"));

        Key().ShouldBe(SetupPlaybookKeys.MailMicrosoft);
        StepId().ShouldBe("code");
        _store.Read(run => run!.Playbook.Steps.Select(step => step.Id).ToList()).ShouldNotContain("sign-in");
    }

    [Test]
    public void An_address_proposal_does_not_touch_the_run_of_another_kind()
    {
        _store.Start(new SetupPlaybookRun(Catalogue.DefaultOf(SourceKind.Slack)));

        _recorder.ProviderRecognised(Proposal("anna@gmail.com"));

        Key().ShouldBe("slack");
        StepId().ShouldBe("connect");
    }

    [Test]
    public void A_picked_playbook_stays_when_the_address_is_not_recognised_and_yields_to_a_recognised_provider()
    {
        StartMail();
        _recorder.ProviderRecognised(Proposal("anna@a-customer.example"));
        _store.Change(run => run.SwitchTo(Catalogue.Get(SetupPlaybookKeys.MailHostPoint)));

        _recorder.ProviderRecognised(Proposal("anna@a-customer.example"));
        Key().ShouldBe(SetupPlaybookKeys.MailHostPoint);

        _recorder.ProviderRecognised(Proposal("anna@gmail.com"));
        Key().ShouldBe("mail-gmail");
    }

    [Test]
    public void An_unrecognised_address_after_a_recognised_one_goes_back_to_the_general_playbook()
    {
        StartMail();
        _recorder.ProviderRecognised(Proposal("anna@gmail.com"));

        _recorder.ProviderRecognised(Proposal("anna@a-customer.example"));

        Key().ShouldBe(SetupPlaybookKeys.MailGeneric);
        StepId().ShouldBe("sign-in");
    }

    [Test]
    public void A_second_try_with_a_new_dialog_goes_back_to_the_password_step()
    {
        StartMail();
        var mailbox = Guid.NewGuid();
        _recorder.ProviderRecognised(Proposal("anna@gmail.com"));
        _recorder.MailboxSaved(mailbox);
        _recorder.ConnectionTested(mailbox, SourceConnectionTestResult.Failure(SourceConnectionTestKind.ServerUnreachable));
        StepId().ShouldBe("check");
        _store.Read(run => run!.LastErrorCode).ShouldBe("SourceConnectionTestKind.ServerUnreachable");

        _recorder.ProviderRecognised(Proposal("anna@gmail.com"));

        StepId().ShouldBe("sign-in");
        _store.Read(run => run!.LastErrorCode).ShouldBeNull();
    }

    [Test]
    public void A_microsoft_sign_in_in_another_mail_playbook_switches_to_the_microsoft_playbook()
    {
        StartMail();
        _recorder.ProviderRecognised(Proposal("anna@a-company.example"));
        Key().ShouldBe(SetupPlaybookKeys.MailGeneric);

        _recorder.MicrosoftStarted(StartMicrosoftSignInResult.Started);

        Key().ShouldBe(SetupPlaybookKeys.MailMicrosoft);
        StepId().ShouldBe("confirm");
    }

    [Test]
    public void A_microsoft_sign_in_does_not_touch_the_run_of_another_kind()
    {
        _store.Start(new SetupPlaybookRun(Catalogue.DefaultOf(SourceKind.WhatsApp)));

        _recorder.MicrosoftStarted(StartMicrosoftSignInResult.Started);
        _recorder.MicrosoftStarted(StartMicrosoftSignInResult.MicrosoftUnavailable);
        _recorder.MicrosoftCompleted(CompleteMicrosoftSignInResult.Declined);

        Key().ShouldBe("whatsapp");
        StepId().ShouldBe("start");
        _store.Read(run => run!.LastErrorCode).ShouldBeNull();
    }

    [Test]
    public void The_password_way_runs_through_saved_and_verified()
    {
        StartMail();
        var mailbox = Guid.NewGuid();
        _recorder.ProviderRecognised(Proposal("anna@gmail.com"));

        _recorder.MailboxSaved(mailbox);
        StepId().ShouldBe("check");

        _recorder.ConnectionTested(mailbox, SourceConnectionTestResult.Failure(SourceConnectionTestKind.AuthenticationFailed));
        StepId().ShouldBe("check");
        _store.Read(run => run!.LastErrorCode).ShouldBe("SourceConnectionTestKind.AuthenticationFailed");

        _recorder.ConnectionTested(mailbox, SourceConnectionTestResult.ConnectedWithoutCount());
        _store.Read(run => run!.Finished).ShouldBeTrue();
    }

    [TestCase(SourceKind.Slack)]
    [TestCase(SourceKind.Telegram)]
    [TestCase(SourceKind.Mastodon)]
    [TestCase(SourceKind.Misskey)]
    [TestCase(SourceKind.HackerNews)]
    [TestCase(SourceKind.Discourse)]
    public void A_saved_chat_account_finishes_the_run_of_its_kind(SourceKind kind)
    {
        _store.Start(new SetupPlaybookRun(Catalogue.DefaultOf(kind)));

        _recorder.AccountSaved(kind);

        _store.Read(run => run!.Finished).ShouldBeTrue();
    }

    [Test]
    public void A_saved_account_of_another_kind_does_not_move_the_run()
    {
        _store.Start(new SetupPlaybookRun(Catalogue.DefaultOf(SourceKind.Slack)));

        _recorder.AccountSaved(SourceKind.Imap);

        StepId().ShouldBe("connect");
    }

    [TestCase(CompleteMicrosoftSignInResult.Pending, "confirm", null)]
    [TestCase(CompleteMicrosoftSignInResult.Declined, "confirm", "CompleteMicrosoftSignInResult.Declined")]
    [TestCase(CompleteMicrosoftSignInResult.Expired, "confirm", "CompleteMicrosoftSignInResult.Expired")]
    public void A_poll_of_the_microsoft_sign_in_is_recorded_only_when_it_ended(
        CompleteMicrosoftSignInResult result, string expectedStep, string? expectedError)
    {
        StartMail();
        _recorder.ProviderRecognised(Proposal("anna@hotmail.com"));
        _recorder.MicrosoftStarted(StartMicrosoftSignInResult.Started);

        _recorder.MicrosoftCompleted(result);

        StepId().ShouldBe(expectedStep);
        _store.Read(run => run!.LastErrorCode).ShouldBe(expectedError);
    }

    [Test]
    public void A_completed_microsoft_sign_in_finishes_the_run()
    {
        StartMail();
        _recorder.ProviderRecognised(Proposal("anna@hotmail.com"));
        _recorder.MicrosoftStarted(StartMicrosoftSignInResult.Started);

        _recorder.MicrosoftCompleted(CompleteMicrosoftSignInResult.Completed);

        _store.Read(run => run!.Finished).ShouldBeTrue();
    }

    [Test]
    public void A_refused_start_of_the_microsoft_sign_in_is_an_error_of_the_code_step()
    {
        StartMail();
        _recorder.ProviderRecognised(Proposal("anna@hotmail.com"));

        _recorder.MicrosoftStarted(StartMicrosoftSignInResult.ClientRejected);

        StepId().ShouldBe("code");
        _store.Read(run => run!.LastErrorCode).ShouldBe("StartMicrosoftSignInResult.ClientRejected");
    }

    [Test]
    public void A_link_is_recorded_once_per_link_however_often_it_is_polled()
    {
        _store.Start(new SetupPlaybookRun(Catalogue.DefaultOf(SourceKind.WhatsApp)));
        var link = Guid.NewGuid();

        _recorder.LinkStarted(StartLinkResult.Started);
        StepId().ShouldBe("link");

        _recorder.LinkPolled(link, LinkPhase.Waiting, null);
        _recorder.LinkPolled(link, LinkPhase.Failed, LinkFailureReason.Expired);
        _recorder.LinkPolled(link, LinkPhase.Failed, LinkFailureReason.Expired);

        _store.Read(run => run!.SameErrorCount).ShouldBe(1);
        _store.Read(run => run!.LastErrorCode).ShouldBe("LinkFailureReason.Expired");

        _recorder.LinkPolled(Guid.NewGuid(), LinkPhase.Done, null);
        _store.Read(run => run!.Finished).ShouldBeTrue();
    }

    [Test]
    public void A_refused_start_of_a_link_is_an_error_of_the_start_step()
    {
        _store.Start(new SetupPlaybookRun(Catalogue.DefaultOf(SourceKind.Signal)));

        _recorder.LinkStarted(StartLinkResult.HelperUnavailable);

        StepId().ShouldBe("start");
        _store.Read(run => run!.LastErrorCode).ShouldBe("StartLinkResult.HelperUnavailable");
    }

    [Test]
    public void A_link_does_not_touch_a_mail_run()
    {
        StartMail();

        _recorder.LinkStarted(StartLinkResult.HelperUnavailable);
        _recorder.LinkPolled(Guid.NewGuid(), LinkPhase.Failed, LinkFailureReason.Expired);
        _recorder.LinkPolled(Guid.NewGuid(), LinkPhase.Done, null);

        StepId().ShouldBe("address");
        _store.Read(run => run!.LastErrorCode).ShouldBeNull();
    }
}
