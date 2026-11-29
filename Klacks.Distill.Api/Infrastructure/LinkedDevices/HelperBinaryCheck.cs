// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// The result of checking a configured helper binary: usable with its verified path, or the reason it is not.
/// </summary>
public sealed record HelperBinaryCheck(string? VerifiedPath, HelperUnavailableReason? Reason)
{
    public bool IsUsable => Reason is null;

    public static HelperBinaryCheck Usable(string path) => new(path, null);

    public static HelperBinaryCheck Refused(HelperUnavailableReason reason) => new(null, reason);
}
