// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Builds the warning note of a mail whose own provider's check says it does not come from the service it claims (design D17): the
/// fixed topic, advice and reason in the note language, with the service's display name; no expected action, no deadline, kind
/// Notification, importance <see cref="ServiceWarningDefaults.Importance"/>, language "und". Nothing of the mail is used: the forger
/// gets no voice.
/// </summary>
internal static class ServiceWarningNoteFactory
{
    internal static DistilledNote Create(string? serviceKey, string noteLanguage)
    {
        var texts = ServiceWarningTextSelector.For(noteLanguage);
        var name = KnownServices.ByKey(serviceKey)?.DisplayName ?? serviceKey ?? string.Empty;
        return new DistilledNote(
            Format(texts.Topic, name),
            Format(texts.Advice, name),
            null,
            null,
            ServiceWarningDefaults.Importance,
            Format(texts.Reason, name),
            NotifyOnlyDefaults.UndeterminedLanguage,
            NoteKind.Notification);
    }

    private static string Format(string template, string name) => string.Format(CultureInfo.InvariantCulture, template, name);
}
