// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// One row of the sign-in log, in <c>sign_in_event</c> (login design §9): when, what (closed list), how it ended, the sign-in method when
/// one applies, the client address (full, owner decision F9), the device in the closed vocabulary and the session the step concerns. It
/// never holds a password, a code, a token, a session id of a cookie, an e-mail address or a User-Agent; the address is the one string.
/// The session is a plain value without a foreign key, so the log outlives swept sessions and a reset of the owner.
/// </summary>
public class SignInEvent
{
    public Guid Id { get; set; }

    public DateTime OccurredUtc { get; set; }

    public SignInEventKind Kind { get; set; }

    public SignInEventOutcome Outcome { get; set; }

    public OwnerAuthMethod? Method { get; set; }

    [MaxLength(FieldLimits.IpAddressLength)]
    public string? Ip { get; set; }

    public DevicePlatform DevicePlatform { get; set; }

    public DeviceBrowser DeviceBrowser { get; set; }

    public Guid? SessionId { get; set; }

    /// <summary>From when an announced change may be done or a waiting passkey counts as the owner's (outcomes Announced and
    /// Reminder); null otherwise.</summary>
    public DateTime? EffectiveUtc { get; set; }
}
