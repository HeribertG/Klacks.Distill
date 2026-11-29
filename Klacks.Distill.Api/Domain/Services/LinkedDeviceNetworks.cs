// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The one mapping between a helper's network, the account kind it belongs to, the platform of its messages and its wire name in
/// the contract (<c>whatsapp</c>, <c>signal</c>, compared ordinally: no other spelling is a network).
/// </summary>
public static class LinkedDeviceNetworks
{
    public const string WhatsAppWire = "whatsapp";
    public const string SignalWire = "signal";

    public static SourceKind KindOf(HelperNetwork network) => network switch
    {
        HelperNetwork.WhatsApp => SourceKind.WhatsApp,
        HelperNetwork.Signal => SourceKind.Signal,
        _ => throw new ArgumentOutOfRangeException(nameof(network), network, null),
    };

    public static MessagePlatform PlatformOf(HelperNetwork network) => network switch
    {
        HelperNetwork.WhatsApp => MessagePlatform.WhatsApp,
        HelperNetwork.Signal => MessagePlatform.Signal,
        _ => throw new ArgumentOutOfRangeException(nameof(network), network, null),
    };

    public static string WireName(HelperNetwork network) => network switch
    {
        HelperNetwork.WhatsApp => WhatsAppWire,
        HelperNetwork.Signal => SignalWire,
        _ => throw new ArgumentOutOfRangeException(nameof(network), network, null),
    };

    public static bool TryParseWire(string? wire, out HelperNetwork network)
    {
        network = default;
        switch (wire)
        {
            case WhatsAppWire:
                network = HelperNetwork.WhatsApp;
                return true;
            case SignalWire:
                network = HelperNetwork.Signal;
                return true;
            default:
                return false;
        }
    }
}
