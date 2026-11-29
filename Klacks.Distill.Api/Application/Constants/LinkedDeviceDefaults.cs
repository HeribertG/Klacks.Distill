// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// The limits of linked-device helpers (design D1, D5, D7, D9, D16, section 4.6). Each one has a test that measures it with a fake
/// clock. <see cref="IntakeDeadlineSeconds"/> is below the helper's <see cref="HelperAckDeadlineSeconds"/>, and
/// <see cref="IntakeLockWaitSeconds"/> below both, so Distill always answers before the helper gives up.
/// </summary>
public static class LinkedDeviceDefaults
{
    public const int HelperAckDeadlineSeconds = 30;
    public const int IntakeDeadlineSeconds = 20;
    public const int IntakeLockWaitSeconds = 15;
    public const int RouteLockWaitSeconds = 25;
    public const int UnlinkTimeoutSeconds = 10;
    public const int StatusAnswerSeconds = 10;
    public const int TestDrainMaxSeconds = 20;
    public const int TestDrainAnswerSeconds = 25;
    public const int HelloTimeoutSeconds = 10;
    public const int StartAnswerTimeoutSeconds = 30;
    public const int HeartbeatIntervalSeconds = 60;
    public const int HeartbeatMissingSeconds = 180;
    public const int SignalTrafficStaleMinutes = 10;
    public const int SignalReconnectWindowMinutes = 60;
    public const int WhatsAppDrainMinutes = 15;
    public const int WhatsAppDrainMinMinutes = 5;
    public const int WhatsAppDrainMaxMinutes = 60;
    public const int WhatsAppDrainMaxSeconds = 90;
    public const int DrainAnswerGraceSeconds = 15;
    public const int AfterLinkStayMinutes = 10;
    public const int DrainsWithoutCompletionForUnreachable = 3;
    public const int NetworkUnreachableMinutes = 30;
    public const int RestartBackoffFirstSeconds = 2;
    public const int RestartBackoffMaxSeconds = 300;
    public const int HealthyResetMinutes = 30;
    public const int CrashLimit = 6;
    public const int CrashWindowMinutes = 60;
    public const int ShutdownGraceSeconds = 10;
    public const int TerminateGraceSeconds = 5;
    public const int SupervisorTickSeconds = 10;
    public const int LastSyncWriteMinSeconds = 60;
    public const int MaxQueuedLines = 64;
    public const int MaxStderrLinesPerMinute = 120;
    public const int MaxOtherLinesPerMinute = 600;
    public const int StdinWriteTimeoutSeconds = 10;
    public const int LinkExpiryWhatsAppSeconds = 180;
    public const int LinkExpirySignalSeconds = 130;
    public const int MaxPendingLinks = 1;
    public const int LinkSweepIntervalSeconds = 10;
    public const int FinishedLinkKeepSeconds = 60;
    public const int HelperProbeSeconds = 10;
    public const int MissingHelperRecheckSeconds = 60;
    public const int HelperAgeWarningWhatsAppDays = 21;
    public const int HelperAgeWarningSignalDays = 60;
    public const int IdKeyBytes = 32;
    public const string DeviceName = TelegramDefaults.DeviceModel;
}
