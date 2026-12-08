// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// The supervisor's memory of one linked-device account: its running session, its restart and connection policies, the next start
/// time, a terminal error (and its end for a temporary ban), a rejected binary hash, the removal flag, the drain state, the stay after
/// a link, the last reconnect and sync times, the preview switch last sent, the last error written, the notes of earlier sessions, and
/// whether a link of the account is pending (<see cref="Linking"/>: the tick then starts no helper of its own and keeps the slot),
/// whether the slot was made by a removal (<see cref="MadeForRemoval"/>: a removal that is taken back drops it again, so the next tick
/// makes it from the stored account), whether it was made by a link start and not adopted yet (<see cref="MadeForLink"/>: a start
/// that finds no usable helper drops it again) and the unlink answer a refused adoption got during the removal (<see cref="RemovalUnlink"/>).
/// Changed only under <see cref="Gate"/>, except the fields a session's observer sets and the two flags (single writes read by the next
/// tick).
/// </summary>
/// <param name="accountId">The account</param>
/// <param name="network">Its network</param>
/// <param name="lastError">The account's stored last error when the slot was made</param>
public sealed class HelperSlot(Guid accountId, HelperNetwork network, string? lastError)
{
    public volatile bool Removing;

    public volatile bool Linking;

    public volatile bool BinaryReplaced;

    public Guid AccountId { get; } = accountId;

    public HelperNetwork Network { get; } = network;

    public SemaphoreSlim Gate { get; } = new(1, 1);

    public HelperSession? Session { get; set; }

    public TaskCompletionSource SessionEnded { get; set; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public HelperRestartPolicy Restart { get; } = new();

    public HelperConnectionPolicy Connection { get; } = new();

    public DateTime? NextStartUtc { get; set; }

    public string? TerminalError { get; set; }

    public DateTime? TerminalUntilUtc { get; set; }

    public bool Crashing { get; set; }

    public string? RejectedSha256 { get; set; }

    public bool StopCountsAsCrash { get; set; }

    public bool RestartNow { get; set; }

    public bool Draining { get; set; }

    public DateTime? LastDrainStartUtc { get; set; }

    public DateTime? StayUntilUtc { get; set; }

    public DateTime? LastReconnectUtc { get; set; }

    public DateTime? LastSyncWriteUtc { get; set; }

    public DateTime? UnreachableSinceUtc { get; set; }

    public bool? SentPreview { get; set; }

    public string? LastErrorWritten { get; set; } = lastError;

    public string ProtectedSecretUsed { get; set; } = string.Empty;

    public Guid? LinkIdUsed { get; set; }

    public Guid? DeleteLinkAfterEnd { get; set; }

    public int NotifiedBefore { get; set; }

    public bool MadeForRemoval { get; init; }

    public bool MadeForLink { get; set; }

    public RemoteLogoutResult? RemovalUnlink { get; set; }
}
