// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.SetupPlaybooks;

/// <summary>
/// What the controllers of the add dialogs report to the run of a setup playbook after their answer. Without a run every call does
/// nothing. No call carries an address the run keeps, a host or a credential. A new password mailbox is reported with its id
/// (<see cref="MailboxSaved"/>), an account of a chat kind with its kind, a removed account of any kind with its id. A code sign-in
/// and a link are reported with their id when they started, so only the end of that one is recorded. The owner's release of the
/// sign-in halt is reported with the mailbox it released.
/// </summary>
public interface ISetupPlaybookRecorder
{
    void ProviderRecognised(MailboxProposal proposal);

    void AccountSaved(SourceKind kind);

    void MailboxSaved(Guid accountId);

    void AccountRemoved(Guid accountId);

    void ConnectionTested(Guid accountId, SourceConnectionTestResult result);

    void HaltReleased(Guid accountId);

    void MicrosoftStarted(StartMicrosoftSignInResult result, Guid? signInId);

    void MicrosoftCompleted(Guid signInId, CompleteMicrosoftSignInResult result);

    void LinkStarted(StartLinkResult result, Guid? linkId);

    void LinkPolled(Guid linkId, LinkPhase phase, LinkFailureReason? reason);
}
