// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// The own account of a linked device as its helper reports it: the keyed id, the push or profile name, and the last two digits of
/// the own number (the helper never sends more of it). The string form shows nothing of the three.
/// </summary>
public sealed record LinkedDeviceSelf(string Key, string Name, string PhoneLast2)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Key)).Append(" = ").Append(Key?.Length ?? 0);
        return true;
    }
}
