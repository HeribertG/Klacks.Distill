// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;

namespace Klacks.Distill.Tests.Domain.Pseudonymization;

/// <summary>
/// Builders the pseudonymisation tests share: a dictionary from plain strings and the forward pass over one text with a fresh or a given map.
/// </summary>
internal static class PseudonymTestSupport
{
    internal static PseudonymDictionary Dictionary(
        string[]? names = null, string[]? literals = null, string[]? readable = null) =>
        PseudonymDictionary.Build(names ?? [], literals ?? [], readable ?? []);

    internal static string Forward(string text, PseudonymDictionary? dictionary = null, PseudonymMap? map = null) =>
        PseudonymTextPseudonymizer.Pseudonymize(text, dictionary ?? PseudonymDictionary.Empty, map ?? new PseudonymMap());

    internal static string Restore(string text, PseudonymMap map) => PseudonymRestorer.RestoreText(text, map, out _);
}
