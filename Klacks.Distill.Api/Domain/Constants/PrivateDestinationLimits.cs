// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Constants;

/// <summary>
/// The limits of the list of approved private destinations: how many entries it holds, how long a note and the text of a network
/// are, the range of a port, and how long the text may be that is looked up before an approval.
/// </summary>
public static class PrivateDestinationLimits
{
    public const int MaxEntries = 20;
    public const int MaxNoteLength = 100;
    public const int MaxNetworkLength = 49;
    public const int MaxDestinationLength = 255;
    public const int MinPort = 1;
    public const int MaxPort = 65535;
    public const int MaxResolvedAddresses = 16;
}
