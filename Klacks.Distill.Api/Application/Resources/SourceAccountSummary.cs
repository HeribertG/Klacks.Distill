// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

public sealed record SourceAccountSummary(
    Guid Id,
    string DisplayName,
    string Host,
    string UserName,
    string Folder,
    bool IsEnabled,
    DateTime? LastSyncUtc,
    string? LastError,
    SourceAuthKind AuthKind,
    bool NeedsSignIn);
