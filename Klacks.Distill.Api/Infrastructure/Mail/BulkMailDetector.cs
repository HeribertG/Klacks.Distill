// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using MimeKit;

namespace Klacks.Distill.Api.Infrastructure.Mail;

/// <summary>
/// Tells from the headers whether a mail is bulk or automatic (newsletter, mailing list, auto-reply),
/// so that it can be handled without an LLM call.
/// </summary>
internal static class BulkMailDetector
{
    private const string AutoSubmittedHeader = "Auto-Submitted";
    private const string AutoSubmittedNoValue = "no";
    private const string PrecedenceHeader = "Precedence";
    private const char HeaderParameterSeparator = ';';

    private static readonly string[] BulkPrecedenceValues = ["bulk", "list", "junk"];

    private static readonly string[] BulkMarkerHeaders =
        ["List-Id", "List-Unsubscribe", "X-Autoreply", "X-Autorespond"];

    internal static bool IsBulk(HeaderList headers)
    {
        var autoSubmitted = headers[AutoSubmittedHeader];
        if (!string.IsNullOrWhiteSpace(autoSubmitted))
        {
            var token = autoSubmitted.Split(HeaderParameterSeparator)[0].Trim();
            if (!string.Equals(token, AutoSubmittedNoValue, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        var precedence = headers[PrecedenceHeader]?.Trim();
        if (!string.IsNullOrEmpty(precedence)
            && BulkPrecedenceValues.Contains(precedence, StringComparer.OrdinalIgnoreCase))
        {
            return true;
        }

        return BulkMarkerHeaders.Any(name => headers.Contains(name));
    }
}
