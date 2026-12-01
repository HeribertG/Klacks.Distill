// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// No path leads from the assistant to the queries that exist for display only (the note list, its counts, the failed and bulk lists
/// and the bulk done of the UI): they read every note, also those excluded from AI, and carry no model-facing filter. The assistant's
/// own code (the file set of <see cref="AssistantCodeFiles"/>) therefore may not name the message and note-state repositories, the
/// note join <c>NoteRowQuery</c> or the four UI queries; it reads through <c>IAssistantReadRepository</c> only. The call sites of
/// <c>NoteRowQuery</c> themselves are pinned for the whole API by <c>AiEligibleQueryGuardTests</c>, which this guard does not repeat.
/// Documentation and comment lines are skipped. Proven by bad samples. Limit: a name scan, so a new UI query added later must be
/// added to the list here.
/// </summary>
[TestFixture]
public class AssistantDisplayQueryGuardTests
{
    private static readonly string[] DisplayOnlyNames =
    [
        "IMessageRepository", "MessageRepository", "INoteStateRepository", "NoteStateRepository", "NoteRowQuery", "ListNotesQuery",
        "ListFailedMessagesQuery", "ListBulkMessagesQuery", "CountNotesByStateQuery", "MarkShownNotesDoneCommand",
    ];

    [Test]
    public void The_assistant_never_names_a_display_only_query_or_repository()
    {
        var files = AssistantCodeFiles.Paths();

        files.ShouldNotBeEmpty();
        files.SelectMany(path => Violations(File.ReadAllText(path)).Select(name => $"{Path.GetFileName(path)}: {name}")).ShouldBeEmpty();
    }

    [TestCase("private readonly IMessageRepository _messages;", "IMessageRepository")]
    [TestCase("var notes = await mediator.Send(new ListNotesQuery());", "ListNotesQuery")]
    [TestCase("var counts = await handler.Handle(new CountNotesByStateQuery(), token);", "CountNotesByStateQuery")]
    [TestCase("return NoteRowQuery.All(context);", "NoteRowQuery")]
    [TestCase("public Skill(INoteStateRepository states) { }", "INoteStateRepository")]
    [TestCase("IRequestHandler<ListFailedMessagesQuery, List<FailedMessage>> failed", "ListFailedMessagesQuery")]
    public void The_guard_detects(string source, string name)
    {
        Violations(source).ShouldContain(name);
    }

    [Test]
    public void The_guard_leaves_documentation_and_the_assistants_own_names_alone()
    {
        Violations("/// <summary>Not the ListNotesQuery of the UI.</summary>\n// uses NoteRowQuery\nIAssistantReadRepository repository;").ShouldBeEmpty();
        Violations("Task<IReadOnlyList<AssistantNoteItem>> ListNotesAsync(AssistantNoteQuery query);").ShouldBeEmpty();
    }

    private static List<string> Violations(string source)
    {
        var code = string.Join('\n', source.Split('\n').Where(line => !line.TrimStart().StartsWith("//", StringComparison.Ordinal)));
        return DisplayOnlyNames.Where(name => ContainsWord(code, name)).ToList();
    }

    private static bool ContainsWord(string code, string name)
    {
        var from = 0;
        while ((from = code.IndexOf(name, from, StringComparison.Ordinal)) >= 0)
        {
            var before = from == 0 || !char.IsLetterOrDigit(code[from - 1]);
            var after = from + name.Length >= code.Length || !char.IsLetterOrDigit(code[from + name.Length]);
            if (before && after)
            {
                return true;
            }

            from += name.Length;
        }

        return false;
    }
}
