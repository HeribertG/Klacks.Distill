// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Decides which language code may be written into the distiller prompt. Only a short language code (two or three letters,
/// optionally followed by up to two subtags) passes, so a configured value can never carry text into the prompt.
/// </summary>
internal static class NoteLanguageRule
{
    private static readonly Regex Pattern = new(DistillerDefaults.NoteLanguagePattern, RegexOptions.CultureInvariant);

    internal static string Resolve(string? configured) =>
        configured is not null && Pattern.IsMatch(configured) ? configured : DistillerDefaults.DefaultNoteLanguage;
}
