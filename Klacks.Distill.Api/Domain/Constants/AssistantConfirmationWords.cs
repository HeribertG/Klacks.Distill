// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Constants;

/// <summary>
/// The fixed answers that confirm the open action card when the owner types them as his whole next message (lower case, in the
/// composed Unicode form). Anything else, also a longer sentence that starts with one of them, does not confirm.
/// </summary>
public static class AssistantConfirmationWords
{
    public static IReadOnlySet<string> All { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        "ja", "ja bitte", "ja, mach", "mach das", "bestätigt",
        "yes", "yes please", "do it", "confirm",
        "oui", "oui, vas-y", "confirme",
        "sì", "si", "sì, fallo", "conferma",
        "ok", "okay",
    };
}
