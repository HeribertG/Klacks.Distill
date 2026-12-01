// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Application.Assistant.Skills;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// Helpers of the skill tests: the parameter dictionary of a call, the JSON a result serialises to, the names of its members and a
/// ready-made note, failed and bulk item.
/// </summary>
internal static class AssistantSkillTestSupport
{
    internal static readonly string[] ForbiddenMemberNames =
    [
        "ExternalId", "InternetMessageId", "OpenUrl", "Url", "Host", "UserName", "ServiceReason", "ChatContext", "ChatThreadTs",
        "ProtectedSecret", "Password", "Token", "Secret",
    ];

    internal static IReadOnlyDictionary<string, object?> Call(params (string Name, object? Value)[] arguments) =>
        arguments.ToDictionary(argument => argument.Name, argument => argument.Value);

    internal static string Json(SkillResult result) => JsonSerializer.Serialize(result.Data);

    internal static HashSet<string> MemberNames(SkillResult result)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        Collect(JsonDocument.Parse(Json(result)).RootElement, names);
        return names;
    }

    internal static AssistantNoteItem Note(Guid? id = null, string subject = "Subject") => new(
        id ?? Guid.NewGuid(), new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc), MessagePlatform.Mail, "Mailbox", "Anna Meier",
        "anna@example.org", subject, "Topic", "Gist", false, "Reply", new DateOnly(2026, 12, 5), 4, NoteKind.Request, "Reason",
        NoteState.Open, null);

    internal static AssistantFailedItem Failed(string subject = "Failed") => new(
        Guid.NewGuid(), new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc), MessagePlatform.Mail, "Mailbox", "Anna Meier",
        "anna@example.org", subject, MessageFailureReason.Other, 3);

    internal static AssistantBulkItem Bulk(string subject = "Bulk") => new(
        Guid.NewGuid(), new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc), MessagePlatform.Mail, "Mailbox", "Newsletter",
        "news@example.org", subject, true, false);

    private static void Collect(JsonElement element, HashSet<string> names)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    names.Add(property.Name);
                    Collect(property.Value, names);
                }

                break;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    Collect(item, names);
                }

                break;
        }
    }
}
