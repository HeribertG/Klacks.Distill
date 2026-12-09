// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.SetupPlaybooks;

/// <summary>
/// Turns the answers of the add dialogs into signals and failures of the run. An address proposal chooses the mail playbook (a picked
/// playbook stays while the address names no provider) and goes to the place after the address; a Microsoft sign-in switches a mail
/// run to the Microsoft playbook. The run remembers the id of the code sign-in or link started in it, and only the end of that one
/// is recorded, once, however often it is polled: a renewal, a re-link or the open-link sign-in of an existing account never counts.
/// A saved account, a proposal, a Microsoft sign-in and a link move only a run of their own kind. A password mailbox saved in a mail run is remembered by its id, and
/// only the connection test of such a mailbox moves and counts: a green one finishes the run wherever it stands (the owner may have
/// entered the address again or picked a provider meanwhile), any other result is a failure of the current step. The test of a
/// mailbox the run did not save is ignored, and a mailbox that was removed is no longer awaited (the run then forgets its failure and
/// its halt). A failure carries the mailbox it belongs to, so the sign-in halt and the owner's release are kept per mailbox.
/// <see cref="Failed"/> is the single place a failure enters the run; it also tells the run whether anybody explains the error.
/// </summary>
/// <param name="store">Holds the run</param>
/// <param name="chooser">Chooses the mail playbook for a proposal</param>
/// <param name="catalogue">The shipped playbooks</param>
public sealed class SetupPlaybookRecorder(SetupPlaybookRunStore store, SetupPlaybookChooser chooser, SetupPlaybookCatalogue catalogue)
    : ISetupPlaybookRecorder
{
    public void ProviderRecognised(MailboxProposal proposal) => store.Change(run =>
    {
        if (run.Playbook.Kind != SourceKind.Imap)
        {
            return;
        }

        var chosen = chooser.ForProposal(proposal.Kind, proposal.ProviderName, proposal.Domain);
        if (chosen.Provider is not null || !run.Playbook.Pickable)
        {
            run.SwitchTo(chosen);
        }

        run.Reenter(SetupSignalKind.ProviderRecognised);
    });

    public void AccountSaved(SourceKind kind) => store.Change(run =>
    {
        if (run.Playbook.Kind == kind)
        {
            run.Signal(SetupSignalKind.AccountSaved);
        }
    });

    public void MailboxSaved(Guid accountId) => store.Change(run =>
    {
        if (run.Playbook.Kind != SourceKind.Imap)
        {
            return;
        }

        run.Saved(accountId);
        run.Signal(SetupSignalKind.AccountSaved);
    });

    public void AccountRemoved(Guid accountId) => store.Change(run => run.Forget(accountId));

    public void ConnectionTested(Guid accountId, SourceConnectionTestResult result)
    {
        store.Change(run =>
        {
            if (run.Playbook.Kind != SourceKind.Imap || !run.Holds(accountId))
            {
                return;
            }

            if (result.Kind == SourceConnectionTestKind.Connected)
            {
                run.Finish();
                return;
            }

            Failed(run, SetupErrorCodes.Of(result.Kind), accountId);
        });
    }

    public void HaltReleased(Guid accountId) => store.Change(run => run.ReleaseHalt(accountId));

    public void MicrosoftStarted(StartMicrosoftSignInResult result, Guid? signInId) => store.Change(run =>
    {
        if (run.Playbook.Kind != SourceKind.Imap)
        {
            return;
        }

        run.SwitchTo(catalogue.Get(SetupPlaybookKeys.MailMicrosoft));
        if (result == StartMicrosoftSignInResult.Started)
        {
            Began(run, signInId);
            run.Signal(SetupSignalKind.CodeShown);
            return;
        }

        Failed(run, SetupErrorCodes.Of(result));
    });

    public void MicrosoftCompleted(Guid signInId, CompleteMicrosoftSignInResult result) => store.Change(run =>
    {
        if (run.Playbook.Kind != SourceKind.Imap || !run.IsAttempt(signInId) || result == CompleteMicrosoftSignInResult.Pending)
        {
            return;
        }

        run.EndAttempt();
        if (result == CompleteMicrosoftSignInResult.Completed)
        {
            run.Signal(SetupSignalKind.SignInCompleted);
            return;
        }

        Failed(run, SetupErrorCodes.Of(result));
    });

    public void LinkStarted(StartLinkResult result, Guid? linkId) => store.Change(run =>
    {
        if (!SourceAccountKinds.IsLinkedDeviceKind(run.Playbook.Kind))
        {
            return;
        }

        if (result == StartLinkResult.Started)
        {
            Began(run, linkId);
            run.Signal(SetupSignalKind.CodeShown);
            return;
        }

        Failed(run, SetupErrorCodes.Of(result));
    });

    public void LinkPolled(Guid linkId, LinkPhase phase, LinkFailureReason? reason) => store.Change(run =>
    {
        if (!SourceAccountKinds.IsLinkedDeviceKind(run.Playbook.Kind)
            || phase is not (LinkPhase.Done or LinkPhase.Failed)
            || !run.IsAttempt(linkId))
        {
            return;
        }

        run.EndAttempt();
        if (phase == LinkPhase.Done)
        {
            run.Signal(SetupSignalKind.ConnectionVerified);
            return;
        }

        Failed(run, reason is { } known ? SetupErrorCodes.Of(known) : SetupErrorCodes.Of(LinkFailureReason.HelperFailed));
    });

    private static void Began(SetupPlaybookRun run, Guid? attemptId)
    {
        if (attemptId is { } id)
        {
            run.Started(id);
        }
    }

    private static void Failed(SetupPlaybookRun run, string code, Guid? accountId = null) =>
        run.Fail(code, SetupExplanations.Explains(run.Playbook, code), accountId);
}
