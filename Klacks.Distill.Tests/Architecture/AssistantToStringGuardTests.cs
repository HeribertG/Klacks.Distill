// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using Klacks.Distill.Api.Application.Assistant;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// No record of the assistant prints content in its string form. The suffix rule of <c>MessageContentToStringGuardTests</c> and
/// <c>SecretToStringGuardTests</c> only sees members named like Body, Text, Gist or Token; the assistant's records carry content
/// under other names (Result, Content, Topic, Subject, Message, a dictionary of event data). So here every text member of every
/// record of the assistant namespaces (<c>Application.Assistant</c> with its Resources and Skills, <c>Domain.Services.Assistant</c>
/// with the pseudonymisation, without the copied <c>Providers</c>) is filled with its own marker: a string, an object, a list of
/// strings or a dictionary of text; the generated <c>ToString()</c> must show none of them (a list or dictionary is only shown by a
/// <c>PrintMembers</c> that writes its items, which this also catches). A member that is printed on purpose is
/// on the allow-list as <c>Type.Member</c> with its reason. Proven by bad samples. Limits: record structs (none of the assistant's
/// holds text) and records that hold the text in a nested record or under a generic type are not filled; a class with its own
/// <c>ToString()</c> is covered by its own tests (<c>PseudonymSessionTests</c>, <c>AssistantItemToStringTests</c>).
/// </summary>
[TestFixture]
public class AssistantToStringGuardTests
{
    private const string Marker = "assistant-text-marker-5d1c";
    private const string CloneMethodName = "<Clone>$";
    private const string DictionaryKey = "key";
    private const int MinimumRecords = 10;

    private static readonly string[] ScannedNamespaces =
        ["Klacks.Distill.Api.Application.Assistant", "Klacks.Distill.Api.Domain.Services.Assistant"];

    private static readonly string[] ExcludedNamespaces = ["Klacks.Distill.Api.Domain.Services.Assistant.Providers"];

    private static readonly Dictionary<string, string> PrintedOnPurpose = new(StringComparer.Ordinal)
    {
        ["AssistantStreamEvent.Name"] = "the event name (stream_start, content, done, ...), a Distill constant; the Data of the event is never printed",
        ["ToolResultEntry.Name"] = "the name of the skill the model called, a catalogue name",
        ["AssistantLlm.ApiModelId"] = "the id of the configured model, set by the owner in the settings, no message content",
        ["AssistantKnowledgeResult.Topic"] = "the topic name of a knowledge nugget, a Distill constant; the nugget text is never printed",
        ["SkillParameter.Name"] = "the declared parameter name, catalogue metadata written by Distill",
        ["SkillParameter.Description"] = "the declared parameter description, catalogue metadata written by Distill",
        ["AssistantActionSkillAnswer.Status"] = "the status of an action call, a Distill constant (AssistantActionResults)",
        ["AssistantActionSkillAnswer.Action"] = "the name of an action, a Distill constant (AssistantActionResults)",
        ["AssistantStateResult.NoteLanguage"] = "the configured short language code, checked against the note language pattern",
        ["AssistantStateResult.ReplyVoice"] = "one of the ten fixed voice ids",
        ["AssistantOwnerNotificationsResult.QuietHours"] = "the fixed quiet hours of the installation, a Distill constant (22:00-07:00), no message content",
        ["AssistantNavigationResult.Note"] = "the fixed sentence of the navigation skill, a Distill constant, no message content",
        ["AssistantGuideOpenedResult.Note"] = "the fixed sentence of the skill that opens the channel setup guide, a Distill constant, no message content",
    };

    [Test]
    public void No_assistant_record_prints_a_text_member_in_its_string_form()
    {
        var offenders = Records().SelectMany(PrintedMembers).Where(member => !PrintedOnPurpose.ContainsKey(member)).ToList();

        offenders.ShouldBeEmpty("Override PrintMembers in these records so that ToString() leaves the text members out.");
    }

    [Test]
    public void The_guard_sees_the_records_of_the_assistant()
    {
        var names = Records().Select(type => type.Name).ToList();

        names.Count.ShouldBeGreaterThanOrEqualTo(MinimumRecords);
        names.ShouldContain(nameof(AssistantStreamEvent));
        names.ShouldContain("AssistantNoteItem");
        names.ShouldContain("AssistantHistoryItem");
        names.ShouldContain("ToolResultEntry");
        names.ShouldContain("SkillResult");
        names.ShouldNotContain("LLMMessage");
    }

    [Test]
    public void The_allow_list_names_members_that_exist_and_are_printed()
    {
        var printed = Records().SelectMany(PrintedMembers).ToList();

        PrintedOnPurpose.Keys.Where(entry => !printed.Contains(entry)).ShouldBeEmpty();
    }

    [TestCase(typeof(PrintingString), "PrintingString.Text")]
    [TestCase(typeof(PrintingObject), "PrintingObject.Data")]
    [TestCase(typeof(PrintingStringList), "PrintingStringList.Lines")]
    [TestCase(typeof(PrintingDictionary), "PrintingDictionary.Data")]
    [TestCase(typeof(PrintingGetOnlyString), "PrintingGetOnlyString.Result")]
    public void The_guard_detects_a_record_that_prints_a_text(Type sample, string member)
    {
        PrintedMembers(sample).ShouldBe([member]);
    }

    [TestCase(typeof(HidingString))]
    [TestCase(typeof(HidingDictionary))]
    public void The_guard_leaves_a_record_that_hides_its_text_alone(Type sample)
    {
        PrintedMembers(sample).ShouldBeEmpty();
    }

    private static IEnumerable<Type> Records() =>
        typeof(AssistantStreamEvent).Assembly.GetTypes()
            .Where(type => IsRecord(type) && !type.ContainsGenericParameters
                && ScannedNamespaces.Any(scanned => type.Namespace?.StartsWith(scanned, StringComparison.Ordinal) == true)
                && !ExcludedNamespaces.Any(excluded => type.Namespace?.StartsWith(excluded, StringComparison.Ordinal) == true));

    private static List<string> PrintedMembers(Type type)
    {
        var instance = RuntimeHelpers.GetUninitializedObject(type);
        var members = TextMembers(type).ToList();
        foreach (var member in members)
        {
            member.Set(instance, member.Make($"{Marker}-{member.Name}"));
        }

        var text = instance.ToString() ?? string.Empty;
        return members.Where(member => text.Contains($"{Marker}-{member.Name}", StringComparison.Ordinal)).Select(member => $"{type.Name}.{member.Name}").ToList();
    }

    private static IEnumerable<TextMember> TextMembers(Type type)
    {
        foreach (var property in type.GetProperties(BindingFlags.Instance | BindingFlags.Public))
        {
            var setter = Setter(type, property);
            var make = Maker(property.PropertyType);
            if (setter is not null && make is not null)
            {
                yield return new TextMember(property.Name, setter, make);
            }
        }
    }

    private static Action<object, object?>? Setter(Type type, PropertyInfo property)
    {
        if (property.CanWrite)
        {
            return property.SetValue;
        }

        var backing = type.GetField($"<{property.Name}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
        return backing is null ? null : backing.SetValue;
    }

    private static Func<string, object>? Maker(Type member)
    {
        if (member == typeof(string) || member == typeof(object))
        {
            return marker => marker;
        }

        if (member == typeof(IReadOnlyList<string>) || member == typeof(IReadOnlyCollection<string>) || member == typeof(IEnumerable<string>))
        {
            return marker => new List<string> { marker };
        }

        if (member == typeof(IReadOnlyDictionary<string, object>))
        {
            return marker => new Dictionary<string, object> { [DictionaryKey] = marker };
        }

        return null;
    }

    private static bool IsRecord(Type type) =>
        type.IsClass && type.GetMethod(CloneMethodName, BindingFlags.Instance | BindingFlags.Public) is not null;

    private sealed record TextMember(string Name, Action<object, object?> Set, Func<string, object> Make);

    private sealed record PrintingString(string Text);

    private sealed record PrintingObject(object? Data);

    private sealed record PrintingStringList(IReadOnlyList<string> Lines)
    {
        private bool PrintMembers(StringBuilder builder)
        {
            builder.Append(string.Join(',', Lines));
            return true;
        }
    }

    private sealed record PrintingDictionary(IReadOnlyDictionary<string, object> Data)
    {
        private bool PrintMembers(StringBuilder builder)
        {
            builder.Append(string.Join(',', Data.Values));
            return true;
        }
    }

    private sealed record PrintingGetOnlyString
    {
        public string Result { get; } = string.Empty;
    }

    private sealed record HidingString(string Text)
    {
        private bool PrintMembers(StringBuilder builder) => false;
    }

    private sealed record HidingDictionary(string Name, IReadOnlyDictionary<string, object> Data)
    {
        private bool PrintMembers(StringBuilder builder)
        {
            builder.Append(nameof(Name));
            return true;
        }
    }
}
