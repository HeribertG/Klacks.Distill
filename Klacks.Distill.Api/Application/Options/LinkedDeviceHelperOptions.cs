// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Options;

/// <summary>
/// The section <c>Helpers</c>: the folder of the helpers' stores (default: <c>helpers</c> next to the key ring folder), an optional
/// HTTPS proxy handed to helpers (nothing else of Distill's environment is), the binaries per network, the WhatsApp drain
/// interval (5 to 60 minutes; any other value means the default of 15, design D1 and Amendment A), and whether the supervisor's
/// timer runs (the API tests switch it off and drive it themselves).
/// </summary>
public sealed class LinkedDeviceHelperOptions
{
    public const string SectionName = "Helpers";

    private const string HelpersFolderName = "helpers";

    public string? DataPath { get; set; }

    public string? HttpsProxy { get; set; }

    public HelperBinaryOptions WhatsApp { get; set; } = new();

    public HelperBinaryOptions Signal { get; set; } = new();

    public int WhatsAppDrainMinutes { get; set; } = LinkedDeviceDefaults.WhatsAppDrainMinutes;

    public bool SupervisorEnabled { get; set; } = true;

    public HelperBinaryOptions BinaryFor(HelperNetwork network) => network == HelperNetwork.Signal ? Signal : WhatsApp;

    public int EffectiveWhatsAppDrainMinutes =>
        WhatsAppDrainMinutes is >= LinkedDeviceDefaults.WhatsAppDrainMinMinutes and <= LinkedDeviceDefaults.WhatsAppDrainMaxMinutes
            ? WhatsAppDrainMinutes
            : LinkedDeviceDefaults.WhatsAppDrainMinutes;

    public static string ResolveDataPath(string? configured, string keyRingPath) =>
        !string.IsNullOrWhiteSpace(configured)
            ? configured
            : Path.Combine(Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(keyRingPath))!, HelpersFolderName);
}
