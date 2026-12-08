// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.SetupPlaybooks;

/// <summary>
/// What the controllers of the add dialogs report to the run of a setup playbook after their answer. Without a run every call does
/// nothing. No call carries an address the run keeps, a host or a credential.
/// </summary>
public interface ISetupPlaybookRecorder
{
    void ProviderRecognised(MailboxProposal proposal);

    void AccountSaved(SourceKind kind);

    void ConnectionTested(Guid accountId, SourceConnectionTestResult result);

    void MicrosoftStarted(StartMicrosoftSignInResult result);

    void MicrosoftCompleted(CompleteMicrosoftSignInResult result);

    void LinkStarted(StartLinkResult result);

    void LinkPolled(Guid linkId, LinkPhase phase, LinkFailureReason? reason);
}
