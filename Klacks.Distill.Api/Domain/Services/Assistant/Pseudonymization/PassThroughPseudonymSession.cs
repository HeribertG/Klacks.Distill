// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;

namespace Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;

/// <summary>
/// The session that masks nothing, used when the owner turned the switch off or the model runs inside the installation. Text and
/// arguments pass as they are; a structure is given as the same JSON tree the masking session builds, so the caller treats both alike.
/// </summary>
public sealed class PassThroughPseudonymSession : IPseudonymSession
{
    public bool IsActive => false;

    public string PseudonymizeText(string raw) => raw;

    public string PseudonymizeIdentity(string raw) => raw;

    public string PseudonymizeRestored(string restored) => restored;

    public bool ContainsUnmaskedValue(string text) => false;

    public JsonNode? PseudonymizeValues(object? raw, bool distillAuthored) => PseudonymValueWalker.Walk(raw, text => text);

    public IReadOnlyDictionary<string, object?> RestoreValues(IReadOnlyDictionary<string, object?> arguments, out bool refused)
    {
        refused = false;
        return arguments;
    }

    public string RestoreText(string text) => text;

    public PseudonymStreamRestorer CreateStreamRestorer() => new(new PseudonymMap());
}
