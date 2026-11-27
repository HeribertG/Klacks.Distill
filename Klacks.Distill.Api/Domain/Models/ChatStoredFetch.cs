// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// Result of reading one stored chat message again: found (with the message in memory), gone, provider not usable now, or the token
/// was refused.
/// </summary>
public sealed record ChatStoredFetch(ChatStoredStatus Status, SourceMessage? Message = null);
