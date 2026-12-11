// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Presentation.Constants;

/// <summary>
/// The keys and texts of a refused change of the list of approved private destinations. The key names the reason, so the page can
/// show its own text; no text repeats a submitted value.
/// </summary>
public static class PrivateDestinationErrorTexts
{
    public const string DestinationKey = "Destination";
    public const string NetworkKey = "Network";
    public const string NetworkNotPrivateKey = "NetworkNotPrivate";
    public const string NetworkNeverApprovableKey = "NetworkNeverApprovable";
    public const string NetworkTakenKey = "NetworkTaken";
    public const string PortKey = "Port";
    public const string PortRequiredKey = "PortRequired";
    public const string NoteKey = "Note";
    public const string DestinationNotValid = "The field Destination must be an address, a network in CIDR form or a host name.";
    public const string NetworkNotValid = "The field Network must be an address or a network in CIDR form.";
    public const string NetworkNotPrivate = "The field Network is a public address; it needs no approval.";
    public const string NetworkNeverApprovable = "The field Network cannot be approved.";
    public const string NetworkTaken = "The field Network is already in the list with this port.";
    public const string PortNotValid = "The field Port must be between 1 and 65535.";
    public const string PortRequired = "The field Port is required for an address of the server itself.";
    public const string NoteNotValid = "The field Note is empty once it is cleaned.";
}
