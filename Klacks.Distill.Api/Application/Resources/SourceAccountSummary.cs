// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

public sealed record SourceAccountSummary(
    Guid Id,
    string DisplayName,
    string Host,
    string UserName,
    string Folder,
    bool IsEnabled,
    DateTime? LastSyncUtc,
    string? LastError);
