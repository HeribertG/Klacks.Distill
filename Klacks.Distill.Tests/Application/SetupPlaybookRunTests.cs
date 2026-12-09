// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.SetupPlaybooks;
using Klacks.Distill.Api.Domain.Enums;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The run of a setup playbook as a pure state machine: the signal of a step moves on, a later signal skips ahead, a recognised
/// provider switches the playbook and keeps the place after the address, and identical errors in one step are counted until a success
/// or another step resets them. A finished run records no failure. The run remembers the mailboxes saved in it: until it is finished it
/// awaits their check, which is what holds the channel guide at the kind. The run raises the fallback (the free AI takes over) once per
/// step and reason: the same error four times in a row, an error nobody explains, two failed checks of the general mail playbook
/// beside rejected passwords, and a rejected password after the owner released the sign-in halt; the third rejected password only
/// halts. The halt and its release belong to one mailbox, and forgetting a mailbox forgets its failure and its halt.
/// </summary>
[TestFixture]
public class SetupPlaybookRunTests
{
    private const string Rejected = "SourceConnectionTestKind.AuthenticationFailed";
    private const string Unreachable = "SourceConnectionTestKind.ServerUnreachable";
    private const string TlsFailed = "SourceConnectionTestKind.TlsFailed";
    private const string Halted = "SourceConnectionTestKind.SignInHalted";
    private const string Declined = "CompleteMicrosoftSignInResult.Declined";
    private const string Unexplained = "Something.New";
    private const string Gmail = "mail-gmail";

    private static readonly SetupPlaybookCatalogue Catalogue = new();

    private static SetupPlaybookRun Mail() => new(Catalogue.DefaultOf(SourceKind.Imap));

    [Test]
    public void A_failure_after_the_last_step_is_not_recorded()
    {
        var run = Mail();
        run.Signal(SetupSignalKind.ConnectionVerified);
        run.Finished.ShouldBeTrue();

        run.Fail(Rejected);

        run.LastErrorCode.ShouldBeNull();
        run.FailuresInStep.ShouldBe(0);
        run.RecentErrorCodes.ShouldBeEmpty();
    }

    [Test]
    public void A_run_awaits_the_check_from_the_first_saved_mailbox_until_it_is_finished()
    {
        var run = Mail();
        var mailbox = Guid.NewGuid();
        run.AwaitsCheck.ShouldBeFalse();
        run.Holds(mailbox).ShouldBeFalse();

        run.Saved(mailbox);

        run.AwaitsCheck.ShouldBeTrue();
        run.Holds(mailbox).ShouldBeTrue();
        run.Holds(Guid.NewGuid()).ShouldBeFalse();

        run.Finish();

        run.AwaitsCheck.ShouldBeFalse();
    }

    [Test]
    public void Finishing_ends_the_run_wherever_it_stands_and_forgets_the_last_error()
    {
        var run = Mail();
        run.Signal(SetupSignalKind.ProviderRecognised);
        run.Fail(Rejected);

        run.Finish();

        run.Finished.ShouldBeTrue();
        run.Step.ShouldBeNull();
        run.LastErrorCode.ShouldBeNull();
    }

    [Test]
    public void Switching_the_playbook_keeps_the_saved_mailboxes()
    {
        var run = Mail();
        var mailbox = Guid.NewGuid();
        run.Signal(SetupSignalKind.ProviderRecognised);
        run.Saved(mailbox);

        run.SwitchTo(Catalogue.Get("mail-hostpoint"));

        run.Holds(mailbox).ShouldBeTrue();
        run.AwaitsCheck.ShouldBeTrue();
    }

    [Test]
    public void A_finished_run_stays_finished_whatever_is_reported_to_it()
    {
        var run = Mail();
        var mailbox = Guid.NewGuid();
        run.Signal(SetupSignalKind.ProviderRecognised);
        run.Saved(mailbox);
        run.Finish();

        run.Reenter(SetupSignalKind.ProviderRecognised);
        run.Signal(SetupSignalKind.AccountSaved);
        run.SwitchTo(Catalogue.Get("mail-hostpoint"));
        run.Saved(Guid.NewGuid());

        run.Finished.ShouldBeTrue();
        run.Playbook.Key.ShouldBe("mail-generic");
        run.AwaitsCheck.ShouldBeFalse();
    }

    [Test]
    public void A_run_finished_by_its_last_signal_awaits_no_check_any_more()
    {
        var run = new SetupPlaybookRun(Catalogue.Get("mail-microsoft"));
        run.Saved(Guid.NewGuid());
        run.AwaitsCheck.ShouldBeTrue();

        run.Signal(SetupSignalKind.SignInCompleted);

        run.Finished.ShouldBeTrue();
        run.AwaitsCheck.ShouldBeFalse();
    }

    [Test]
    public void A_forgotten_mailbox_is_no_longer_awaited()
    {
        var run = Mail();
        var removed = Guid.NewGuid();
        var kept = Guid.NewGuid();
        run.Saved(removed);
        run.Saved(kept);

        run.Forget(removed);

        run.Holds(removed).ShouldBeFalse();
        run.AwaitsCheck.ShouldBeTrue();

        run.Forget(kept);

        run.AwaitsCheck.ShouldBeFalse();
        run.Finished.ShouldBeFalse();
    }

    [Test]
    public void A_run_starts_at_the_first_step()
    {
        var run = Mail();

        run.Step!.Id.ShouldBe("address");
        run.Next!.Id.ShouldBe("sign-in");
        run.Finished.ShouldBeFalse();
    }

    [Test]
    public void The_signal_of_the_current_step_moves_to_the_next_step()
    {
        var run = Mail();

        run.Signal(SetupSignalKind.ProviderRecognised);
        run.Step!.Id.ShouldBe("sign-in");

        run.Signal(SetupSignalKind.AccountSaved);
        run.Step!.Id.ShouldBe("check");
        run.Next.ShouldBeNull();

        run.Signal(SetupSignalKind.ConnectionVerified);
        run.Finished.ShouldBeTrue();
        run.Step.ShouldBeNull();
    }

    [Test]
    public void A_signal_of_a_later_step_skips_ahead_and_a_signal_no_step_waits_for_is_ignored()
    {
        var run = Mail();

        run.Signal(SetupSignalKind.AccountSaved);
        run.Step!.Id.ShouldBe("check");

        run.Signal(SetupSignalKind.CodeShown);
        run.Step!.Id.ShouldBe("check");
    }

    [Test]
    public void A_signal_of_a_step_that_is_already_done_is_ignored()
    {
        var run = Mail();
        run.Signal(SetupSignalKind.AccountSaved);

        run.Signal(SetupSignalKind.ProviderRecognised);

        run.Step!.Id.ShouldBe("check");
    }

    [Test]
    public void A_recognised_provider_switches_the_playbook_and_keeps_the_place_after_the_address()
    {
        var run = Mail();
        run.SwitchTo(Catalogue.Get("mail-gmail"));
        run.Signal(SetupSignalKind.ProviderRecognised);

        run.Playbook.Key.ShouldBe("mail-gmail");
        run.Step!.Id.ShouldBe("sign-in");

        run.SwitchTo(Catalogue.Get(SetupPlaybookKeys.MailMicrosoft));

        run.Playbook.Key.ShouldBe(SetupPlaybookKeys.MailMicrosoft);
        run.Step!.Id.ShouldBe("code");
    }

    [Test]
    public void Switching_before_the_address_was_entered_starts_the_other_playbook_at_its_first_step()
    {
        var run = Mail();

        run.SwitchTo(Catalogue.Get("mail-gmail"));

        run.Step!.Id.ShouldBe("address");
    }

    [Test]
    public void Switching_to_the_same_playbook_changes_nothing()
    {
        var run = Mail();
        run.Signal(SetupSignalKind.AccountSaved);
        run.Fail(Rejected);

        run.SwitchTo(Catalogue.DefaultOf(SourceKind.Imap));

        run.Step!.Id.ShouldBe("check");
        run.SameErrorCount.ShouldBe(1);
    }

    [Test]
    public void Switching_to_the_playbook_of_another_kind_is_refused()
    {
        var run = Mail();

        Should.Throw<InvalidOperationException>(() => run.SwitchTo(Catalogue.DefaultOf(SourceKind.Slack)));
    }

    [Test]
    public void The_same_error_in_the_same_step_is_counted()
    {
        var run = Mail();
        run.Signal(SetupSignalKind.AccountSaved);

        run.Fail(Rejected);
        run.Fail(Rejected);

        run.LastErrorCode.ShouldBe(Rejected);
        run.SameErrorCount.ShouldBe(2);
        run.FailuresInStep.ShouldBe(2);
    }

    [Test]
    public void Another_error_starts_the_count_of_identical_errors_again()
    {
        var run = Mail();
        run.Signal(SetupSignalKind.AccountSaved);
        run.Fail(Rejected);
        run.Fail(Rejected);

        run.Fail(Unreachable);

        run.SameErrorCount.ShouldBe(1);
        run.FailuresInStep.ShouldBe(3);
        run.RecentErrorCodes.ShouldBe([Rejected, Rejected, Unreachable]);
    }

    [Test]
    public void A_success_or_another_step_resets_the_counters()
    {
        var run = Mail();
        run.Fail(Rejected);
        run.Fail(Rejected);

        run.Signal(SetupSignalKind.ProviderRecognised);

        run.SameErrorCount.ShouldBe(0);
        run.FailuresInStep.ShouldBe(0);
        run.LastErrorCode.ShouldBeNull();
    }

    [Test]
    public void Entering_the_address_again_goes_back_to_the_step_after_the_address()
    {
        var run = Mail();
        run.Signal(SetupSignalKind.AccountSaved);
        run.Fail(Rejected);

        run.Reenter(SetupSignalKind.ProviderRecognised);

        run.Step!.Id.ShouldBe("sign-in");
        run.SameErrorCount.ShouldBe(0);

        run.Fail(Rejected);
        run.Reenter(SetupSignalKind.ProviderRecognised);

        run.SameErrorCount.ShouldBe(1);
    }

    [Test]
    public void The_recent_error_codes_keep_only_the_last_five()
    {
        var run = Mail();

        for (var index = 0; index < SetupPlaybookDefaults.RecentErrorLimit + 2; index++)
        {
            run.Fail(index % 2 == 0 ? Rejected : Unreachable);
        }

        run.RecentErrorCodes.Count.ShouldBe(SetupPlaybookDefaults.RecentErrorLimit);
    }

    [Test]
    public void An_error_code_is_the_enum_type_and_its_value()
    {
        SetupErrorCodes.Of(SourceConnectionTestKind.AuthenticationFailed).ShouldBe(Rejected);
        SetupErrorCodes.AuthenticationFailed.ShouldBe(Rejected);
        SetupErrorCodes.OfAccountError("NeedsSignIn").ShouldBe("SourceAccountErrors.NeedsSignIn");
    }

    private static SetupPlaybookRun AtCheck(string key)
    {
        var run = new SetupPlaybookRun(Catalogue.Get(key));
        run.Signal(SetupSignalKind.AccountSaved);
        return run;
    }

    [Test]
    public void The_same_error_four_times_in_the_same_step_raises_the_loop_and_three_times_does_not()
    {
        var run = AtCheck(Gmail);

        run.Fail(Unreachable);
        run.Fail(Unreachable);
        run.Fail(Unreachable);
        run.PendingFallback.ShouldBeNull();

        run.Fail(Unreachable);

        run.PendingFallback.ShouldBe(SetupFallbackReason.Loop);
    }

    [Test]
    public void Another_error_in_between_starts_the_loop_count_again()
    {
        var run = AtCheck(Gmail);
        run.Fail(Unreachable);
        run.Fail(Unreachable);
        run.Fail(Unreachable);

        run.Fail(TlsFailed);
        run.Fail(Unreachable);

        run.PendingFallback.ShouldBeNull();
    }

    [Test]
    public void A_success_or_another_step_starts_the_loop_count_again()
    {
        var run = new SetupPlaybookRun(Catalogue.Get(SetupPlaybookKeys.MailMicrosoft));
        run.Signal(SetupSignalKind.ProviderRecognised);
        run.Fail(Declined);
        run.Fail(Declined);
        run.Fail(Declined);

        run.Signal(SetupSignalKind.CodeShown);
        run.Fail(Declined);

        run.PendingFallback.ShouldBeNull();
    }

    [Test]
    public void The_loop_is_raised_once_per_step_however_often_the_error_returns()
    {
        var run = AtCheck(Gmail);
        for (var attempt = 0; attempt < SetupPlaybookDefaults.LoopLimit; attempt++)
        {
            run.Fail(Unreachable);
        }

        run.TakeFallback().ShouldBe(new SetupFallbackTaken(SetupFallbackReason.Loop, Unreachable));
        run.Fail(Unreachable);
        run.Fail(Unreachable);

        run.PendingFallback.ShouldBeNull();
        run.TakeFallback().ShouldBeNull();
    }

    [Test]
    public void The_third_rejected_password_halts_the_run_and_raises_no_fallback()
    {
        var run = AtCheck(Gmail);
        var account = Guid.NewGuid();

        run.Fail(Rejected, accountId: account);
        run.Fail(Rejected, accountId: account);
        run.Fail(Halted, accountId: account);

        run.Halted.ShouldBeTrue();
        run.HaltedAccountId.ShouldBe(account);
        run.PendingFallback.ShouldBeNull();
    }

    [Test]
    public void After_the_deliberate_click_a_fourth_rejection_hands_over_to_the_free_ai_and_halts_again()
    {
        var run = AtCheck(Gmail);
        var account = Guid.NewGuid();
        run.Fail(Rejected, accountId: account);
        run.Fail(Rejected, accountId: account);
        run.Fail(Halted, accountId: account);

        run.ReleaseHalt(account);
        run.Halted.ShouldBeFalse();
        run.Fail(Rejected, accountId: account);

        run.PendingFallback.ShouldBe(SetupFallbackReason.SignInHaltPassed);
        run.Halted.ShouldBeTrue();
        run.HaltedAccountId.ShouldBe(account);
    }

    [Test]
    public void The_release_of_another_mailbox_does_not_lift_the_halt()
    {
        var run = AtCheck(Gmail);
        var account = Guid.NewGuid();
        run.Fail(Halted, accountId: account);

        run.ReleaseHalt(Guid.NewGuid());

        run.Halted.ShouldBeTrue();
    }

    [Test]
    public void A_rejection_of_another_mailbox_after_the_release_does_not_hand_over()
    {
        var run = AtCheck(Gmail);
        var account = Guid.NewGuid();
        run.Fail(Halted, accountId: account);
        run.ReleaseHalt(account);

        run.Fail(Rejected, accountId: Guid.NewGuid());

        run.PendingFallback.ShouldBeNull();
        run.Halted.ShouldBeFalse();
    }

    [Test]
    public void A_rejection_without_a_release_never_hands_over()
    {
        var run = AtCheck(Gmail);

        run.Fail(Rejected);
        run.Fail(Rejected);

        run.PendingFallback.ShouldBeNull();
    }

    [Test]
    public void An_error_kind_without_an_explanation_raises_the_fallback_at_once()
    {
        var run = AtCheck(Gmail);

        run.Fail(Unexplained, explained: false);

        run.PendingFallback.ShouldBe(SetupFallbackReason.MissingExplanation);
    }

    [Test]
    public void The_generic_playbook_gives_up_after_two_failed_checks_and_a_known_provider_does_not()
    {
        var generic = AtCheck(SetupPlaybookKeys.MailGeneric);
        generic.Fail(Unreachable);
        generic.PendingFallback.ShouldBeNull();
        generic.Fail(TlsFailed);
        generic.PendingFallback.ShouldBe(SetupFallbackReason.UnknownProvider);

        var known = AtCheck(Gmail);
        known.Fail(Unreachable);
        known.Fail(TlsFailed);
        known.PendingFallback.ShouldBeNull();
    }

    [Test]
    public void A_rejected_password_in_the_generic_playbook_belongs_to_the_halt_not_to_the_unknown_provider()
    {
        var run = AtCheck(SetupPlaybookKeys.MailGeneric);

        run.Fail(Rejected);
        run.Fail(Rejected);
        run.PendingFallback.ShouldBeNull();

        run.Fail(Halted, accountId: Guid.NewGuid());

        run.PendingFallback.ShouldBeNull();
        run.Halted.ShouldBeTrue();
    }

    [Test]
    public void One_rejected_password_between_two_other_failures_does_not_delay_the_unknown_provider()
    {
        var run = AtCheck(SetupPlaybookKeys.MailGeneric);

        run.Fail(Unreachable);
        run.Fail(Rejected);
        run.PendingFallback.ShouldBeNull();
        run.Fail(TlsFailed);

        run.PendingFallback.ShouldBe(SetupFallbackReason.UnknownProvider);
    }

    [Test]
    public void A_fallback_that_was_taken_is_remembered_until_the_step_changes()
    {
        var run = AtCheck(Gmail);
        run.Fail(Unexplained, explained: false);
        var serial = run.FallbackSerial;

        run.TakeFallback();

        run.PendingFallback.ShouldBeNull();
        run.LastFallback.ShouldBe(SetupFallbackReason.MissingExplanation);
        run.FallbackSerial.ShouldBe(serial);

        run.Signal(SetupSignalKind.ConnectionVerified);
        run.LastFallback.ShouldBeNull();
    }

    [Test]
    public void A_finished_run_raises_no_fallback_and_is_not_halted()
    {
        var run = AtCheck(Gmail);
        run.Finish();

        run.Fail(Unexplained, explained: false);
        run.Fail(Halted, accountId: Guid.NewGuid());

        run.PendingFallback.ShouldBeNull();
        run.Halted.ShouldBeFalse();
    }

    [Test]
    public void Forgetting_the_mailbox_of_the_last_failure_forgets_the_failure()
    {
        var run = Mail();
        var mailbox = Guid.NewGuid();
        run.Saved(mailbox);
        run.Signal(SetupSignalKind.AccountSaved);
        run.Fail(Rejected, accountId: mailbox);

        run.Forget(mailbox);

        run.LastErrorCode.ShouldBeNull();
        run.SameErrorCount.ShouldBe(0);
        run.FailuresInStep.ShouldBe(0);
    }

    [Test]
    public void Forgetting_another_mailbox_keeps_the_failure_and_the_halt()
    {
        var run = Mail();
        var failed = Guid.NewGuid();
        var other = Guid.NewGuid();
        run.Saved(failed);
        run.Saved(other);
        run.Signal(SetupSignalKind.AccountSaved);
        run.Fail(Halted, accountId: failed);

        run.Forget(other);
        run.Forget(Guid.NewGuid());

        run.LastErrorCode.ShouldBe(Halted);
        run.Halted.ShouldBeTrue();
        run.HaltedAccountId.ShouldBe(failed);
    }

    [Test]
    public void Forgetting_the_halted_mailbox_lifts_the_halt_and_keeps_the_failure_of_another_mailbox()
    {
        var run = Mail();
        var halted = Guid.NewGuid();
        var other = Guid.NewGuid();
        run.Saved(halted);
        run.Saved(other);
        run.Signal(SetupSignalKind.AccountSaved);
        run.Fail(Halted, accountId: halted);
        run.Fail(Unreachable, accountId: other);

        run.Forget(halted);

        run.Halted.ShouldBeFalse();
        run.HaltedAccountId.ShouldBeNull();
        run.LastErrorCode.ShouldBe(Unreachable);
    }

    [Test]
    public void Forgetting_the_released_mailbox_ends_the_release()
    {
        var run = Mail();
        var mailbox = Guid.NewGuid();
        run.Saved(mailbox);
        run.Signal(SetupSignalKind.AccountSaved);
        run.Fail(Halted, accountId: mailbox);
        run.ReleaseHalt(mailbox);

        run.Forget(mailbox);
        run.Fail(Rejected, accountId: mailbox);

        run.PendingFallback.ShouldBeNull();
        run.Halted.ShouldBeFalse();
    }

    [Test]
    public void The_run_knows_only_the_last_attempt_started_in_it_until_that_ended()
    {
        var run = Mail();
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        run.IsAttempt(first).ShouldBeFalse();

        run.Started(first);
        run.Started(second);

        run.IsAttempt(first).ShouldBeFalse();
        run.IsAttempt(second).ShouldBeTrue();

        run.EndAttempt();

        run.IsAttempt(second).ShouldBeFalse();
    }
}
