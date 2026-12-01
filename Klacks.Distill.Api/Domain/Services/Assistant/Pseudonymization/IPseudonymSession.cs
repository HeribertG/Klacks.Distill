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
    /// Masks again a text the model wrote and the provider already restored, before it goes into the next request: every value this
    /// turn minted a token for (also one the dictionary does not know, such as a sender masked as a whole) goes back to its token, and
    /// the rest of the text is masked as raw text. Restoring and this are inverse to each other for what the turn minted.
    /// </summary>
    /// <param name="restored">The restored text of an earlier round</param>
    string PseudonymizeRestored(string restored);

    /// <summary>
    /// Masks a value that names a person or an account (a sender name, a sender address, an account name) as a whole, also when the
    /// dictionary does not know it: a value the text pass masks completely keeps that token, any other value becomes one name token.
    /// An empty value stays as it is.
    /// </summary>
    /// <param name="raw">The raw value of the field</param>
    string PseudonymizeIdentity(string raw);

    /// <summary>
    /// A detection only, nothing is replaced: true when the text still holds a value the session would mask (a mail address, a
    /// phone number, a web address, an IBAN, an AHV number, a name, handle or host of the dictionary). Reference numbers (long digit
    /// runs and card numbers) do not count, because ids and counts in a result look like them. Always false for the pass-through session. The safety net of the provider decorator uses it on the final request.
    /// </summary>
    /// <param name="text">Text that is about to leave, which should carry tokens only</param>
    bool ContainsUnmaskedValue(string text);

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
