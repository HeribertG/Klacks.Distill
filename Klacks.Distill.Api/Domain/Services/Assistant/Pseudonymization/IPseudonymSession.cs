// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;

namespace Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;

/// <summary>
/// The one owner of the pseudonymisation of a turn. The turn service applies it exactly once to every raw input as it enters the
/// request (the owner's message, each stored history message, each skill result) and never to text that already carries this turn's
/// tokens; the provider decorator only restores. Text that Distill wrote itself (the system prompt, knowledge, frame notices) never
/// passes it. The pass-through form is used when the switch is off or the model runs locally; it leaves everything as it is.
/// </summary>
public interface IPseudonymSession
{
    /// <summary>True when this session masks; false for the pass-through session.</summary>
    bool IsActive { get; }

    /// <summary>Masks one raw text: pattern values, names, handles and hosts become tokens, token-shaped foreign text is neutralised.</summary>
    /// <param name="raw">The raw text from the owner, the history or a note</param>
    string PseudonymizeText(string raw);

    /// <summary>
    /// Masks every string value of a structure (a skill result) and gives it as a JSON tree; numbers, ids, dates and enums are not
    /// text. When the data was written by Distill itself, nothing is masked, but the shape is the same.
    /// </summary>
    /// <param name="raw">The structure</param>
    /// <param name="distillAuthored">True for text written by Distill (knowledge)</param>
    JsonNode? PseudonymizeValues(object? raw, bool distillAuthored);

    /// <summary>
    /// Puts the real values back into the arguments of a tool call. <paramref name="refused"/> is true when an argument carries a
    /// canonical token this turn never minted, and the call must not run.
    /// </summary>
    /// <param name="arguments">The arguments as the model wrote them</param>
    /// <param name="refused">True when the call must be refused</param>
    IReadOnlyDictionary<string, object?> RestoreValues(IReadOnlyDictionary<string, object?> arguments, out bool refused);

    /// <summary>Puts the real values back into a text the model wrote.</summary>
    /// <param name="text">What the model wrote</param>
    string RestoreText(string text);

    /// <summary>A new restorer for one streamed answer.</summary>
    PseudonymStreamRestorer CreateStreamRestorer();
}
