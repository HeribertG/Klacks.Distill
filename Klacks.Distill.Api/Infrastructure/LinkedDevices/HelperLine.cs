// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// One parsed helper line: its type <c>t</c> and the JSON object (a clone, independent of the parsed document). The string form shows
/// the type only.
/// </summary>
public sealed record HelperLine(string Type, JsonElement Root)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Type)).Append(" = ").Append(Type);
        return true;
    }
}
