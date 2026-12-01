// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;

/// <summary>
/// What a folded phrase key of the dictionary stands for: the name entry, which part of it (0 is the whole name, 1 and more a name
/// part by the position of the word), and whether the word in the text must start with a capital letter (true for name parts).
/// </summary>
/// <param name="Entry">The name the phrase belongs to</param>
/// <param name="PartNumber">0 for the whole name, else the number of the word</param>
/// <param name="RequiresCapital">True when only a capitalised word of the text may match</param>
public sealed record PseudonymPhrase(PseudonymEntry Entry, int PartNumber, bool RequiresCapital);
