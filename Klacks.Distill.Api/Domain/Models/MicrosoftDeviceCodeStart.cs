// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// One device code request: the kind, and the codes when it started.
/// </summary>
public sealed class MicrosoftDeviceCodeStart
{
    private MicrosoftDeviceCodeStart(MicrosoftDeviceCodeStartKind kind, MicrosoftDeviceCode? codes)
    {
        Kind = kind;
        Codes = codes;
    }

    public MicrosoftDeviceCodeStartKind Kind { get; }

    public MicrosoftDeviceCode? Codes { get; }

    public static MicrosoftDeviceCodeStart Started(MicrosoftDeviceCode codes) => new(MicrosoftDeviceCodeStartKind.Started, codes);

    public static MicrosoftDeviceCodeStart Of(MicrosoftDeviceCodeStartKind kind) => new(kind, null);
}