// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// A mailbox Distill reads. <see cref="ProtectedSecret"/> holds the encrypted password of a <see cref="SourceAuthKind.Password"/>
/// account or the encrypted refresh token of a <see cref="SourceAuthKind.MicrosoftOAuth"/> account. <see cref="NeedsSignIn"/> is set
/// when Microsoft rejected the refresh token; the account is then not read until a new sign-in.
/// </summary>
public class SourceAccount
{
    public Guid Id { get; set; }

    public SourceKind Kind { get; set; }

    public SourceAuthKind AuthKind { get; set; }

    [MaxLength(FieldLimits.NameLength)]
    public string DisplayName { get; set; } = string.Empty;

    [MaxLength(FieldLimits.HostLength)]
    public string Host { get; set; } = string.Empty;

    public int Port { get; set; }

    public bool UseSsl { get; set; }

    [MaxLength(FieldLimits.NameLength)]
    public string UserName { get; set; } = string.Empty;

    [MaxLength(FieldLimits.ProtectedSourceSecretLength)]
    public string ProtectedSecret { get; set; } = string.Empty;

    [MaxLength(FieldLimits.NameLength)]
    public string Folder { get; set; } = string.Empty;

    public long? UidValidity { get; set; }

    public long? LastSeenUid { get; set; }

    public bool IsEnabled { get; set; }

    public bool NeedsSignIn { get; set; }

    [MaxLength(FieldLimits.ErrorLength)]
    public string? LastError { get; set; }

    public DateTime? LastSyncUtc { get; set; }

    public DateTime CreatedUtc { get; set; }
}