// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// One counter of the persistent sign-in brake, in <c>auth_throttle</c>: the counted failures of the running window, when that window
/// began, until when the counter is locked and how often an escalating counter has locked (the next lock lasts twice as long). The key
/// names the scope and, for an address, the address prefix; it holds no password, no code and no token.
/// </summary>
public class AuthThrottleEntry
{
    [MaxLength(AuthThrottleDefaults.KeyLength)]
    public string Key { get; set; } = string.Empty;

    public int Failures { get; set; }

    public DateTime WindowStartUtc { get; set; }

    public DateTime? LockedUntilUtc { get; set; }

    public int LockLevel { get; set; }
}
