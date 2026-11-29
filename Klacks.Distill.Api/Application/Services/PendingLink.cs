// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// One link in progress (design D9). It holds the new store key until the link ends (then it is zeroed), the current step's data
/// (the QR string or the pairing code, a secret while it is valid), whether its helper has reported the linked device (set at once,
/// before the result is stored, so a removal knows the new device must be unlinked) and, once finished, the result. It holds a running helper, so it
/// lives in Application, not Domain. A class, not a record: its text form never shows the key or the data. Changes happen under
/// <see cref="Gate"/>.
/// </summary>
/// <param name="id">The link id (also the store folder)</param>
/// <param name="accountId">The pre-generated id of a new account, or the existing account of a re-link</param>
/// <param name="network">The network</param>
/// <param name="displayName">The cleaned display name of a new account</param>
/// <param name="iconKey">The icon of a new account</param>
/// <param name="usedProtectedSecret">For a re-link, the secret read at its start (the write is conditional on it); null for a new link</param>
/// <param name="storeKey">The new store key</param>
/// <param name="expiresUtc">When the link ends at the latest</param>
public sealed class PendingLink(
    Guid id, Guid accountId, HelperNetwork network, string displayName, string? iconKey, string? usedProtectedSecret, byte[] storeKey,
    DateTime expiresUtc)
{
    private bool _linkedReported;

    public Guid Id { get; } = id;

    public Guid AccountId { get; } = accountId;

    public HelperNetwork Network { get; } = network;

    public string DisplayName { get; } = displayName;

    public string? IconKey { get; } = iconKey;

    public string? UsedProtectedSecret { get; } = usedProtectedSecret;

    public bool IsRelink => UsedProtectedSecret is not null;

    public byte[] StoreKey { get; } = storeKey;

    public DateTime ExpiresUtc { get; } = expiresUtc;

    public SemaphoreSlim Gate { get; } = new(1, 1);

    public TaskCompletionSource SessionReady { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public ILinkedDeviceLinkSession? Session { get; set; }

    public LinkPhase Phase { get; private set; } = LinkPhase.Waiting;

    public bool IsCode { get; private set; }

    public string? LinkData { get; private set; }

    public DateTime? StepExpiresUtc { get; private set; }

    public LinkFailureReason? FailureReason { get; private set; }

    public Guid? ResultAccountId { get; private set; }

    public bool? Renewed { get; private set; }

    public DateTime? FinishedUtc { get; private set; }

    public bool IsFinished => Phase is LinkPhase.Done or LinkPhase.Failed;

    public bool LinkedReported => Volatile.Read(ref _linkedReported);

    public void MarkLinked() => Volatile.Write(ref _linkedReported, true);

    public void ShowStep(bool isCode, string linkData, DateTime expiresUtc)
    {
        Phase = LinkPhase.Step;
        IsCode = isCode;
        LinkData = linkData;
        StepExpiresUtc = expiresUtc < ExpiresUtc ? expiresUtc : ExpiresUtc;
    }

    public void Finish(LinkPhase phase, LinkFailureReason? reason, Guid? accountId, bool? renewed, DateTime nowUtc)
    {
        Phase = phase;
        FailureReason = reason;
        ResultAccountId = accountId;
        Renewed = renewed;
        FinishedUtc = nowUtc;
        LinkData = null;
        CryptographicOperations.ZeroMemory(StoreKey);
    }

    public LinkStatus ToStatus() => new(
        Phase, Phase == LinkPhase.Step ? (IsCode ? LinkMethod.Code : LinkMethod.Qr) : null, Phase == LinkPhase.Step ? LinkData : null,
        Phase == LinkPhase.Step ? StepExpiresUtc ?? ExpiresUtc : ExpiresUtc, ResultAccountId, Renewed, FailureReason);
}
