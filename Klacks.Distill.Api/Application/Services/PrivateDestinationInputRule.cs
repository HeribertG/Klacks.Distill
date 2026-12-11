// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Checks the port and the note of a new or changed approved private destination. The note is cleaned like an untrusted name (one
/// line, no control or format characters, trimmed); a note that is empty once cleaned is refused, no note at all is fine. A
/// destination that needs a port (an address of the server itself) is refused without one, and the same network with the same
/// port is stored only once.
/// </summary>
public static class PrivateDestinationInputRule
{
    /// <param name="destinationClass">The class of the network of the entry</param>
    /// <param name="canonicalNetwork">The network of the entry in its stored form</param>
    /// <param name="port">The port as sent</param>
    /// <param name="rawNote">The note as sent</param>
    /// <param name="existing">The stored entries</param>
    /// <param name="ownId">The id of the entry being changed; null for a new one</param>
    /// <param name="note">The cleaned note; null when there is none</param>
    /// <returns>Null when the entry may be stored, otherwise why not</returns>
    public static PrivateDestinationWriteOutcome? Check(
        PrivateDestinationClass destinationClass,
        string canonicalNetwork,
        int? port,
        string? rawNote,
        IReadOnlyList<ApprovedPrivateDestination> existing,
        Guid? ownId,
        out string? note)
    {
        note = null;
        if (port is < PrivateDestinationLimits.MinPort or > PrivateDestinationLimits.MaxPort)
        {
            return PrivateDestinationWriteOutcome.PortNotValid;
        }

        if (destinationClass == PrivateDestinationClass.ApprovableWithPort && port is null)
        {
            return PrivateDestinationWriteOutcome.PortRequired;
        }

        if (!string.IsNullOrWhiteSpace(rawNote))
        {
            note = TextSanitizer.CleanName(rawNote, PrivateDestinationLimits.MaxNoteLength);
            if (note.Length == 0)
            {
                return PrivateDestinationWriteOutcome.NoteNotValid;
            }
        }

        return existing.Any(entry => entry.Id != ownId
            && entry.Port == port
            && string.Equals(entry.Network, canonicalNetwork, StringComparison.Ordinal))
                ? PrivateDestinationWriteOutcome.NetworkTaken
                : null;
    }
}
