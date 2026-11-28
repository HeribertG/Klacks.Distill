// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Text;
using System.Text;
using Klacks.Distill.Tests.Infrastructure;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// Looks for secrets in captured responses and log lines. Each secret is looked for as given, percent-encoded, as base64url and as hex
/// of its UTF-8 bytes, each in any letter case (so the upper-case form is caught too). A finding names the kind of the secret, the form
/// and where it was found (the log category and message template, or the response part number), never the secret itself.
/// </summary>
internal static class SecretLeakScan
{
    private const string AsGiven = "as given";
    private const string PercentEncoded = "percent-encoded";
    private const string Base64UrlForm = "base64url";
    private const string HexForm = "hex";

    internal static string? FindLeak(
        IReadOnlyList<(string Kind, string Value)> secrets,
        IReadOnlyList<(string Kind, string Value)> logOnlySecrets,
        IReadOnlyList<string> responses,
        IReadOnlyList<LogEntry> entries)
    {
        foreach (var (kind, value) in secrets)
        {
            foreach (var (form, text) in FormsOf(value))
            {
                for (var index = 0; index < responses.Count; index++)
                {
                    if (Holds(responses[index], text))
                    {
                        return $"A secret of kind '{kind}' ({form}) appears in response part #{index}.";
                    }
                }
            }
        }

        foreach (var (kind, value) in secrets.Concat(logOnlySecrets))
        {
            foreach (var (form, text) in FormsOf(value))
            {
                foreach (var entry in entries)
                {
                    if (Holds(entry.Message, text))
                    {
                        return $"A secret of kind '{kind}' ({form}) appears in the message of a log line (category '{entry.Category}', template '{entry.Template}').";
                    }

                    if (entry.ExceptionText is { } exceptionText && Holds(exceptionText, text))
                    {
                        return $"A secret of kind '{kind}' ({form}) appears in the exception text of a log line (category '{entry.Category}', template '{entry.Template}').";
                    }
                }
            }
        }

        return null;
    }

    private static bool Holds(string text, string form) => text.Contains(form, StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<(string Form, string Text)> FormsOf(string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        yield return (AsGiven, value);
        yield return (PercentEncoded, Uri.EscapeDataString(value));
        yield return (Base64UrlForm, Base64Url.EncodeToString(bytes));
        yield return (HexForm, Convert.ToHexString(bytes));
    }
}
