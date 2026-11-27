// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Tests.Infrastructure;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// Looks for secrets in captured responses and log lines. A finding names the kind of the secret and where it was found (the
/// log category and message template, or the response part number), never the secret itself.
/// </summary>
internal static class SecretLeakScan
{
    internal static string? FindLeak(
        IReadOnlyList<(string Kind, string Value)> secrets,
        IReadOnlyList<(string Kind, string Value)> logOnlySecrets,
        IReadOnlyList<string> responses,
        IReadOnlyList<LogEntry> entries)
    {
        foreach (var (kind, value) in secrets)
        {
            for (var index = 0; index < responses.Count; index++)
            {
                if (responses[index].Contains(value, StringComparison.Ordinal))
                {
                    return $"A secret of kind '{kind}' appears in response part #{index}.";
                }
            }
        }

        foreach (var (kind, value) in secrets.Concat(logOnlySecrets))
        {
            foreach (var entry in entries)
            {
                if (entry.Message.Contains(value, StringComparison.Ordinal))
                {
                    return $"A secret of kind '{kind}' appears in the message of a log line (category '{entry.Category}', template '{entry.Template}').";
                }

                if (entry.ExceptionText?.Contains(value, StringComparison.Ordinal) == true)
                {
                    return $"A secret of kind '{kind}' appears in the exception text of a log line (category '{entry.Category}', template '{entry.Template}').";
                }
            }
        }

        return null;
    }
}
