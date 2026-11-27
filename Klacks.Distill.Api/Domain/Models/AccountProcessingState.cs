// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// The values of an account that decide how its next message is handled, read fresh from the database by key inside a running pass:
/// kind, processing mode, preview switch, whether messages from bots and apps are read, and whether the account is enabled.
/// </summary>
public sealed record AccountProcessingState(
    SourceKind Kind, SourceProcessingMode ProcessingMode, bool NotifyPreviewEnabled, bool IsEnabled, bool IncludeBotMessages = true);
