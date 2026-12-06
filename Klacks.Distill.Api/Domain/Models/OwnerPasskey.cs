// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// One passkey of the owner, in <c>owner_passkey</c> (login design §5): the credential id the authenticator names (unique), its COSE
/// public key, the last signature counter, the authenticator model (AAGUID, all zero for most synced passkeys), the reachable
/// transports from a closed list and the owner's own label. A passkey added in a restricted session (recovery way) stays in its wait
/// until <see cref="UntrustedUntilUtc"/>: until then it opens only restricted sessions and cancels nothing (<see cref="IsTrustedAt"/>). No private key ever reaches the server. The string form names the type
/// only, so a log line that prints it never shows the label or a key.
/// </summary>
public class OwnerPasskey
{
    public Guid Id { get; set; }

    public int OwnerId { get; set; }

    [MaxLength(PasskeyDefaults.CredentialIdMaxBytes)]
    public byte[] CredentialId { get; set; } = [];

    [MaxLength(PasskeyDefaults.PublicKeyMaxBytes)]
    public byte[] PublicKey { get; set; } = [];

    public long SignCount { get; set; }

    public Guid AaGuid { get; set; }

    [MaxLength(PasskeyDefaults.LabelMaxLength)]
    public string Label { get; set; } = string.Empty;

    public PasskeyTransports Transports { get; set; }

    public DateTime CreatedUtc { get; set; }

    public DateTime? LastUsedUtc { get; set; }

    public DateTime? UntrustedUntilUtc { get; set; }

    /// <param name="nowUtc">The moment the trust is taken at</param>
    public bool IsTrustedAt(DateTime nowUtc) => UntrustedUntilUtc is null || UntrustedUntilUtc <= nowUtc;

    public override string ToString() => nameof(OwnerPasskey);
}
