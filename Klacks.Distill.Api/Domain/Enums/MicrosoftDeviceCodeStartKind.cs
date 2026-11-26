// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// Outcome of a device code request. <see cref="Unavailable"/>: no usable answer (network, timeout, a server status, an unreadable
/// body, or an OAuth error other than a rejected application); trying again later may work. <see cref="ClientRejected"/>: Microsoft
/// rejected the configured application itself (<c>invalid_client</c> or <c>unauthorized_client</c>), so the client id or the app
/// registration must be corrected; trying again does not help.
/// </summary>
public enum MicrosoftDeviceCodeStartKind
{
    Started = 0,
    Unavailable = 1,
    ClientRejected = 2,
}