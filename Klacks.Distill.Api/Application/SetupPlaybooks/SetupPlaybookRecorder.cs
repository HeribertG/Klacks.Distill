// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.SetupPlaybooks;

/// <summary>
/// Turns the answers of the add dialogs into signals and failures of the run. An address proposal chooses the mail playbook (a picked
/// playbook stays while the address names no provider) and goes to the place after the address; a Microsoft sign-in switches a mail
/// run to the Microsoft playbook; a link is recorded once when it ended, however often it is polled. A saved account, a proposal, a
/// Microsoft sign-in and a link move only a run of their own kind, and a connection test moves and counts only in a mail run (no
/// other playbook has a step or a stumble for it; the test does not say which kind of account it tested); a green test ends the check
/// step only while the run stands at it, so the test of another mailbox cannot skip the steps before. <see cref="Failed"/> is the single place a failure enters the run.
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

    public void ConnectionTested(Guid accountId, SourceConnectionTestResult result)
    {
        store.Change(run =>
        {
            if (run.Playbook.Kind != SourceKind.Imap)
            {
                return;
            }

            if (result.Kind == SourceConnectionTestKind.Connected)
            {
                if (run.Step?.DoneOn == SetupSignalKind.ConnectionVerified)
                {
                    run.Signal(SetupSignalKind.ConnectionVerified);
                }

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
