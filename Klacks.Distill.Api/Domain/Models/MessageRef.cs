// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

public class MessageRef
{
    public Guid Id { get; set; }

    public Guid SourceAccountId { get; set; }

    [MaxLength(FieldLimits.ExternalIdLength)]
    public string ExternalId { get; set; } = string.Empty;

    public MessagePlatform Platform { get; set; }

    [MaxLength(FieldLimits.NameLength)]
    public string SenderName { get; set; } = string.Empty;

    [MaxLength(FieldLimits.HostLength)]
    public string SenderAddress { get; set; } = string.Empty;

    [MaxLength(FieldLimits.SubjectLength)]
    public string Subject { get; set; } = string.Empty;

    public DateTime ReceivedUtc { get; set; }

    public ProcessingState State { get; set; }

    public int Attempts { get; set; }

    public bool BulkPreChecked { get; set; }

    public int BulkCheckTries { get; set; }

    public bool BulkPromoted { get; set; }

    public DateTime CreatedUtc { get; set; }
}