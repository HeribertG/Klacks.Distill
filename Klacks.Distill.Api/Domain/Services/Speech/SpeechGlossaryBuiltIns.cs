// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Frozen;

namespace Klacks.Distill.Api.Domain.Services.Speech;

/// <summary>
/// The names Distill knows without the owner adding them, with the mishearings the local recognition (Parakeet) is known to produce.
/// Kept conservative: a mishearing that is a common word of a language (German "Distel", "die Style") applies only to German speech,
/// where the owner reported them; a term that is a common word itself ("Slack", "Outlook", "Telegram") has no mishearing that is a
/// word. The terms without mishearings only help the AI correction. "Dodi", the name of the assistant (owner decision 2026-12-11),
/// carries the mishearings of the recognition test of that day and is German only, since "Doti" and "Toti" are Italian words.
/// </summary>
public static class SpeechGlossaryBuiltIns
{
    private const string German = "de";

    private static readonly IReadOnlySet<string> GermanOnly = new[] { German }.ToFrozenSet(StringComparer.Ordinal);

    public static IReadOnlyList<SpeechGlossaryRule> All { get; } =
    [
        new("Distill", ["Distel", "die Style", "Distil", "Dis Till"], GermanOnly),
        new("Distill", ["Destill"]),
        new("Dodi", ["Todi", "Toti", "Totti", "Totie", "Doti", "Dothi", "Dudi", "Doty", "Toty"], GermanOnly),
        new("Klacksy", ["Klaxi", "Clacksy", "Klacksi", "Klaksi", "Klacksie", "Klaxy"]),
        new("Klacks", ["Klax", "Clacks", "Klaks"]),
        new("Hostpoint", ["Host Point", "Host-Point"]),
        new("Qwen", ["Quen", "Kwen", "Qwenn"]),
        new("DeepSeek", ["Deep Seek"]),
        new("WhatsApp", ["Whats App", "Watsapp", "Wotsapp"]),
        new("Misskey", ["Miss Key", "Miskey"]),
        new("Outlook", ["Autluk", "Outluk"], GermanOnly),
        new("Slack", []),
        new("Telegram", []),
        new("Mastodon", []),
        new("Signal", []),
        new("Discourse", []),
        new("Hacker News", []),
        new("Parakeet", []),
    ];
}
