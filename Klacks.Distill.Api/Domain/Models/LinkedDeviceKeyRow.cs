// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// The single row of <c>linked_device_key</c>: the installation's id key (design D11) protected with Data Protection, never in clear.
/// One row at most (<see cref="Constants.SingleRowIds.LinkedDeviceKey"/>).
/// </summary>
public class LinkedDeviceKeyRow
{
    public int Id { get; set; }

    public string ProtectedKey { get; set; } = string.Empty;

    public DateTime CreatedUtc { get; set; }
}
