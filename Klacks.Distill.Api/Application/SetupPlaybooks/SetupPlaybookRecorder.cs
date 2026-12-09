// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.SetupPlaybooks;

/// <summary>
/// Turns the answers of the add dialogs into signals and failures of the run. An address proposal chooses the mail playbook (a picked
/// playbook stays while the address names no provider) and goes to the place after the address; a Microsoft sign-in switches a mail
/// run to the Microsoft playbook; a link is recorded once when it ended, however often it is polled. A saved account, a proposal, a
/// Microsoft sign-in and a link move only a run of their own kind. A password mailbox saved in a mail run is remembered by its id, and
/// only the connection test of such a mailbox moves and counts: a green one finishes the run wherever it stands (the owner may have
/// entered the address again or picked a provider meanwhile), any other result is a failure of the current step. The test of a
/// mailbox the run did not save is ignored, and a mailbox that was removed is no longer awaited. <see cref="Failed"/> is the single place a failure enters the run.
/// </summary>
/// <param name="store">Holds the run</param>
/// <param name="chooser">Chooses the mail playbook for a proposal</param>
/// <param name="catalogue">The shipped playbooks</param>
public sealed class SetupPlaybookRecorder(SetupPlaybookRunStore store, SetupPlaybookChooser chooser, SetupPlaybookCatalogue catalogue)
    : ISetupPlaybookRecorder
{
    private Guid _lastEndedLink;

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

            Failed(run, SetupErrorCodes.Of(result.Kind));
        });
    }

    public void MicrosoftStarted(StartMicrosoftSignInResult result) => store.Change(run =>
    {
        if (run.Playbook.Kind != SourceKind.Imap)
        {
            return;
        }

        run.SwitchTo(catalogue.Get(SetupPlaybookKeys.MailMicrosoft));
        if (result == StartMicrosoftSignInResult.Started)
        {
            run.Signal(SetupSignalKind.CodeShown);
            return;
        }

        Failed(run, SetupErrorCodes.Of(result));
    });

    public void MicrosoftCompleted(CompleteMicrosoftSignInResult result) => store.Change(run =>
    {
        if (run.Playbook.Kind != SourceKind.Imap)
        {
            return;
        }

        switch (result)
        {
            case CompleteMicrosoftSignInResult.Pending:
                return;
            case CompleteMicrosoftSignInResult.Completed:
                run.Signal(SetupSignalKind.SignInCompleted);
                return;
            default:
                Failed(run, SetupErrorCodes.Of(result));
                return;
        }
    });

    public void LinkStarted(StartLinkResult result) => store.Change(run =>
    {
        if (!SourceAccountKinds.IsLinkedDeviceKind(run.Playbook.Kind))
        {
            return;
        }

        if (result == StartLinkResult.Started)
        {
            run.Signal(SetupSignalKind.CodeShown);
            return;
        }

        Failed(run, SetupErrorCodes.Of(result));
    });

    public void LinkPolled(Guid linkId, LinkPhase phase, LinkFailureReason? reason) => store.Change(run =>
    {
        if (!SourceAccountKinds.IsLinkedDeviceKind(run.Playbook.Kind)
            || phase is not (LinkPhase.Done or LinkPhase.Failed)
            || linkId == _lastEndedLink)
        {
            return;
        }

        _lastEndedLink = linkId;
        if (phase == LinkPhase.Done)
        {
            run.Signal(SetupSignalKind.ConnectionVerified);
            return;
        }

        Failed(run, reason is { } known ? SetupErrorCodes.Of(known) : SetupErrorCodes.Of(LinkFailureReason.HelperFailed));
    });

    private static void Failed(SetupPlaybookRun run, string code) => run.Fail(code);
}
