// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using System.Runtime.CompilerServices;
using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The model-facing items print their ids and kinds and none of their text: an exception message or a log line built from one of
/// them must not carry a note, a sender or a subject.
/// </summary>
[TestFixture]
public class AssistantItemToStringTests
{
    private const string Marker = "item-text-marker-93f4";

    private static readonly Type[] TextItems = [typeof(AssistantNoteItem), typeof(AssistantFailedItem), typeof(AssistantBulkItem)];

    [TestCaseSource(nameof(TextItems))]
    public void The_string_form_shows_ids_and_kinds_but_no_text(Type type)
    {
        var instance = RuntimeHelpers.GetUninitializedObject(type);
        var id = Guid.NewGuid();
        type.GetProperty(nameof(AssistantNoteItem.Id))!.SetValue(instance, id);
        type.GetProperty(nameof(AssistantNoteItem.Platform))!.SetValue(instance, MessagePlatform.Slack);
        foreach (var property in type.GetProperties(BindingFlags.Instance | BindingFlags.Public).Where(property => property.PropertyType == typeof(string)))
        {
            property.SetValue(instance, Marker);
        }

        var text = instance.ToString()!;

        text.ShouldNotContain(Marker);
        text.ShouldContain(id.ToString());
        text.ShouldContain(nameof(MessagePlatform.Slack));
    }

    [Test]
    public void A_note_item_prints_its_kind_and_state()
    {
        var item = new AssistantNoteItem(
            Guid.NewGuid(), DateTime.UnixEpoch, MessagePlatform.Mail, Marker, Marker, Marker, Marker, Marker, Marker, false, Marker, null, 3,
            NoteKind.Request, Marker, NoteState.SteppedBack, Marker);

        var text = item.ToString();

        text.ShouldNotContain(Marker);
        text.ShouldContain(nameof(NoteKind.Request));
        text.ShouldContain(nameof(NoteState.SteppedBack));
    }
}
