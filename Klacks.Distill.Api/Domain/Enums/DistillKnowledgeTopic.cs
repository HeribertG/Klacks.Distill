// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// The topics of the assistant's knowledge nuggets: what the model may be told about Distill itself. Each value has one embedded text
/// of the same name (<c>Application/Assistant/Knowledge/&lt;Name&gt;.md</c>); a feature that changes what the owner can do adds or
/// changes its nugget in the same change.
/// </summary>
public enum DistillKnowledgeTopic
{
    WhatTheAssistantCanDo,
    WhatGoesToTheModel,
    Pseudonymisation,
    AssistantHistory,
    NotesAndStates,
    NoteRetention,
    AiExclusionAndNotifyOnly,
    TokenBudget,
    DistillNeverSends,
    Sources,
    SpokenReplies,
    MicrophoneInput,
    AutomaticReading,
    AssistantActions,
    OwnerNotifications,
    StartGreeting,
    ExternalAiTools,
    SignInAndSecurity,
    TwoFactorSignIn,
    ProviderDiscovery,
    Passkeys,
    SecurityAlerts,
    RecoveryWay,
    AiProvidersAndModels,
    ChannelSetupGuide,
    MicrosoftMailbox,
    SignalHelperInstall,
    SetupPlaybooks,
    ChannelVault,
    SetupSafetyNet,
    LocalAddress,
    ChannelSetupTips,
    ChannelVaultExtension,
    SpeechModels,
    NotesKeyboard,
    MailboxSetup,
    NoteLanguage,
    CompanyServer,
    MailAnsweredAndRecheck,
    SpeechNameListAndCorrection,
    SenderBlockRules,
    Briefing,
    OwnApplicationIds,
    ReadingPasses,
    ExplainButton,
    AnnouncedChanges,
    ApprovedPrivateDestinations,
    SpeechCleanup,
}
