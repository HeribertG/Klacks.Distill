// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// Splits the "services:" section of a Compose file into one text block per service (two-space indented keys), enough for the
/// guards on the company-server templates; it is no YAML parser.
/// </summary>
internal static class ComposeText
{
    private const string ServicesKey = "services:";
    private const string ServiceIndent = "  ";

    internal static IReadOnlyDictionary<string, string> ServiceBlocks(string compose)
    {
        var blocks = new Dictionary<string, string>(StringComparer.Ordinal);
        var lines = compose.Replace("\r\n", "\n").Split('\n');
        var inServices = false;
        string? current = null;
        var buffer = new List<string>();
        foreach (var line in lines)
        {
            if (!line.StartsWith(' ') && line.Length > 0 && !line.StartsWith('#'))
            {
                Flush();
                inServices = line.TrimEnd() == ServicesKey;
                continue;
            }

            if (!inServices)
            {
                continue;
            }

            if (line.StartsWith(ServiceIndent, StringComparison.Ordinal) && line.Length > ServiceIndent.Length && line[ServiceIndent.Length] != ' ' && line.TrimEnd().EndsWith(':'))
            {
                Flush();
                current = line.Trim().TrimEnd(':');
                continue;
            }

            buffer.Add(line);
        }

        Flush();
        return blocks;

        void Flush()
        {
            if (current is not null)
            {
                blocks[current] = string.Join('\n', buffer);
            }

            current = null;
            buffer.Clear();
        }
    }
}
