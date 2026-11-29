// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Tests.LinkedDevices;

/// <summary>
/// Keys and messages of the contract fixtures. The keys come from <c>docs/helper-contract/id-key-vectors.json</c>; the preview text
/// carries a marker that the leak scans look for.
/// </summary>
internal static class LinkedDeviceTestData
{
    internal const string SelfKey = "2X6XV2P3CR47AGJDN44N6BEHER";
    internal const string AnnaKey = "O7TBTSPXUPELZV7TGQG6QVAQKE";
    internal const string GroupKey = "4OIKWRQT5VUM4TUP62OFGBEEZO";
    internal const string SignalSenderKey = "SSLHIOV4ISQZB4A3Y6JF22AHMD";
    internal const string AnnaName = "Anna Name-Marker-71c4";
    internal const string GroupLabel = "Verein Label-Marker-0d2e";
    internal const string PreviewMarker = "preview-text-marker-5a9b";
    internal const string TestKeyBase64 = "AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8=";

    internal static readonly DateTime Sent = new(2026, 11, 28, 8, 5, 0, DateTimeKind.Utc);

    internal static byte[] TestKey => Convert.FromBase64String(TestKeyBase64);

    internal static LinkedDeviceMessage Direct(long seq, string? messageId = null) => new(
        seq, $"{AnnaKey}:3EB0A1{seq:D10}{messageId}", AnnaKey, false, AnnaName, AnnaKey, AnnaName, false, ChatContext.DirectMessage,
        Sent.AddMinutes(seq), false, false, false, false, null, $"Kommst du morgen? {PreviewMarker}");

    internal static LinkedDeviceMessage Mention(long seq) => new(
        seq, $"{GroupKey}:3EB0B2{seq:D10}", GroupKey, true, GroupLabel, AnnaKey, AnnaName, false, ChatContext.Mention,
        Sent.AddMinutes(seq), false, false, false, false, null, $"@Owner schau mal {PreviewMarker}");

    internal static LinkedDeviceMessage SignalDirect(long seq) => new(
        seq, $"{SignalSenderKey}:{1764316800000 + seq}", SignalSenderKey, false, "Bea", SignalSenderKey, "Bea", false,
        ChatContext.DirectMessage, Sent.AddMinutes(seq), false, false, false, false, null, $"Hi {PreviewMarker}");
}
