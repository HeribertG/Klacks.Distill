// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// What the owner enters to create an MCP token: a label (checked by the handler: one to sixty characters, no control character),
/// whether results are masked (the default) and the access mode (only <see cref="McpAccessMode.Read"/> is offered in this delivery).
/// </summary>
public sealed class McpTokenInput
{
    public string Label { get; set; } = string.Empty;

    [EnumDataType(typeof(McpMasking))]
    public McpMasking Masking { get; set; } = McpMasking.Masked;

    [EnumDataType(typeof(McpAccessMode))]
    public McpAccessMode AccessMode { get; set; } = McpAccessMode.Read;
}
