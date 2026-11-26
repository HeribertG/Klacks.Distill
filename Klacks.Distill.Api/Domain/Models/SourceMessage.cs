// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

public sealed record SourceMessage(
    long Uid,
    string ExternalId,
    string SenderName,
    string SenderAddress,
    string Subject,
    DateTime ReceivedUtc,
    string BodyText,
    bool IsBulk,
    MessagePlatform Platform);
