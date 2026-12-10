// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// Every query over <c>MessageRefs</c> in Application and Infrastructure either applies <c>AiEligible()</c> or sits in a method on the
/// allow-list below, which holds the methods that legitimately read every row (lists for the UI, dedup lookups, the chat re-read,
/// inserts). A new query without either fails, so no later selection for a model can forget the AI exclusion silently. The scan sees
/// the DbSet <c>MessageRefs</c> and the generic <c>Set&lt;MessageRef&gt;()</c>; it cannot see a query that reaches references through
/// a navigation property of another entity, so a second test forbids such a property in the domain models (none exists today). Not
/// caught either: raw SQL against <c>message_ref</c>, which the code does not use outside tests and migrations. Because the allow-list
/// names the reusable note join <c>NoteRowQuery.All</c>, a second scan pins who may call <c>NoteRowQuery</c> at all (outside the
/// class itself): the note list, its counts, the bulk done and the one note answered by the check on return, each with its reason; comments and XML documentation are ignored. A
/// <c>using static</c> or alias import of <c>NoteRowQuery</c> is refused outside the class itself, because the calls through it carry
/// no class name the scan could see.
/// </summary>
[TestFixture]
public partial class AiEligibleQueryGuardTests
{
    private const string ApplicationFolder = "Application";
    private const string InfrastructureFolder = "Infrastructure";
    private const string EligibleFilter = "AiEligible()";
    private const string NoteRowQueryClass = "NoteRowQuery";
    private const string NoteRowQueryImport = "<static or alias import of NoteRowQuery>";

    private static readonly Dictionary<string, string> AllowedMethods = new(StringComparer.Ordinal)
    {
        ["MessageRepository.FindRefAsync"] = "dedup lookup of one reference by account and external id",
        ["MessageRepository.AddRefAsync"] = "insert, not a selection",
        ["MessageRepository.AddChatBacklogRefAsync"] = "insert with the backlog count of its account, not a selection",
        ["MessageRepository.ListFailedAsync"] = "failed list for the UI",
        ["MessageRepository.ListBulkAsync"] = "bulk list for the UI",
        ["MessageRepository.ListPendingChatAsync"] = "chat re-read; excluded rows get a template note without any model",
        ["MessageRepository.ListExternalIdsSinceAsync"] = "dedup of chat messages already captured",
        ["MessageRepository.ListAiExcludedExternalIdsAsync"] =
            "selects the excluded rows on purpose and returns their external ids only, so they can be kept out of model requests",
        ["MessageRepository.AddNotifiedRefAsync"] =
            "insert of a linked-device reference together with its note, not a selection",
        ["MessageRepository.HasNoteAsync"] =
            "dedup lookup after a lost commit answer: whether one reference of an account has a note, a yes or no only",
        ["MessageRepository.MarkNoteDeletedBySenderAsync"] =
            "update of the note of one reference excluded from AI by account and external id; nothing is read for a model",
        ["MessageRepository.ListLinkSourcesAsync"] =
            "open links of the note list for the UI: display only, never model-facing; excluded rows need their link as well",
        ["NoteRowQuery.All"] =
            "the note join of the UI list, its counts and the owner's own done and kept-open facts: display only, never model-facing",
        ["AssistantDictionarySource.ListDictionaryValuesAsync"] =
            "builds the local masking dictionary from every reference; values only replace text and are never sent to a model",
        ["MessagePurgeRepository.ListWithExpiredNoteAsync"] =
            "retention purge: lists the references whose note expired by id, state and mailbox position, to delete or bare them; never a selection for a model",
        ["MessagePurgeRepository.ListWaitingOlderThanAsync"] =
            "retention purge: lists old references without a note by id, state and mailbox position; never a selection for a model",
        ["MessagePurgeRepository.ListBareMailAsync"] =
            "retention purge: lists bare mail references by id and mailbox position; they hold no text",
        ["MessagePurgeRepository.ApplyAsync"] = "retention purge: the deletion and the baring by id; never a selection for a model",
        ["MailReadStateRepository.ListCheckCandidatesAsync"] =
            "external ids, stored read states and Message-IDs of one account's mail notes for the read-state and trash check in the mailbox; never a selection for a model",
        ["MailReadStateRepository.ListChatCheckCandidatesAsync"] =
            "lists Telegram and Slack notes to ask their source for the read state (external id, context, thread); no text, nothing reaches a model",
        ["MailReadStateRepository.FindChatRecheckTargetAsync"] =
            "reads one chat note as a recheck candidate (external id, context, thread); no text, nothing reaches a model",
        ["MailReadStateRepository.SaveReadStateAsync"] = "writes the read state of notes by external id; not a selection",
        ["MailReadStateRepository.SaveAnsweredAsync"] = "writes the answered flag of notes by external id; not a selection",
        ["MailReadStateRepository.FindRecheckTargetAsync"] =
            "account, external id, read state and Message-ID of one mail note for the check on the owner's return; never a selection for a model",
        ["MailReadStateRepository.ForgetOtherUidValidityAsync"] =
            "sets the read state of notes under an old UID validity to unknown; not a selection",
    };

    private static readonly Dictionary<string, string> AllowedNoteRowQueryCallers = new(StringComparer.Ordinal)
    {
        ["MessageRepository.ListNotesAsync"] = "one page of a state tab of the note list for the UI: display only",
        ["NoteStateRepository.CountByStateAsync"] = "the tab counts of the note list for the UI: numbers only",
        ["MessageRepository.FindNoteAsync"] =
            "one note as the UI list shows it, answered by the check on the owner's return: display only",
        ["NoteStateRepository.MarkShownDoneAsync"] =
            "the owner's bulk done on the notes he was shown: counts them and writes done_utc only, nothing is read for a model",
    };

    [Test]
    public void Every_message_reference_query_applies_the_ai_filter_or_is_allowed_to_read_every_row()
    {
        var root = RepositoryPaths.ApiRoot();
        var scanned = RepositoryPaths.ApiSourceFiles()
            .Where(path => IsUnder(root, path, ApplicationFolder) || IsUnder(root, path, InfrastructureFolder))
            .ToList();

        var offenders = scanned
            .SelectMany(path => FindUnfilteredQueries(Path.GetFileNameWithoutExtension(path), File.ReadAllText(path)))
            .ToList();

        scanned.ShouldNotBeEmpty();
        offenders.ShouldBeEmpty(
            "These methods query MessageRefs without AiEligible(). Add .AiEligible() when the rows can reach any model; if the method "
            + "legitimately reads every row (a UI list, a dedup lookup, the chat re-read, a deletion), add it with a reason to "
            + "AllowedMethods in AiEligibleQueryGuardTests.");
    }

    [Test]
    public void The_note_join_is_used_only_by_the_note_list_its_counts_and_the_bulk_done()
    {
        var offenders = RepositoryPaths.ApiSourceFiles()
            .Where(path => Path.GetFileNameWithoutExtension(path) != NoteRowQueryClass)
            .SelectMany(path => FindNoteRowQueryCallSites(Path.GetFileNameWithoutExtension(path), File.ReadAllText(path)))
            .Where(site => !AllowedNoteRowQueryCallers.ContainsKey(site))
            .Distinct()
            .ToList();

        offenders.ShouldBeEmpty(
            "NoteRowQuery joins every note with its message reference without AiEligible(); it is allowed for the UI's note list, "
            + "its counts and the owner's bulk done only. Do not call it elsewhere; a selection that can reach a model must start "
            + "from MessageRefs.AiEligible().");
    }

    [Test]
    public void The_note_join_guard_reports_a_new_call_site_and_ignores_documentation()
    {
        const string source = """
            /// <summary>Reads through <see cref="NoteRowQuery.All"/>.</summary>
            public sealed class Digest(DistillDbContext context)
            {
                public Task<int> ForModelAsync(CancellationToken cancellationToken) =>
                    NoteRowQuery.All(context).CountAsync(cancellationToken);
            }
            """;

        FindNoteRowQueryCallSites("Digest", source).ShouldBe(["Digest.ForModelAsync"]);
    }

    [Test]
    public void The_note_join_guard_reports_a_static_or_alias_import_whose_calls_it_cannot_see()
    {
        const string source = """
            using static Klacks.Distill.Api.Infrastructure.Repositories.NoteRowQuery;
            global using static global::Klacks.Distill.Api.Infrastructure.Repositories.NoteRowQuery;
            using Q = Klacks.Distill.Api.Infrastructure.Repositories.NoteRowQuery;
              using   Rows   =   NoteRowQuery ;

            public sealed class Digest(DistillDbContext context)
            {
                public Task<int> ForModelAsync(CancellationToken cancellationToken) =>
                    All(context).CountAsync(cancellationToken);

                public Task<int> ThroughAliasAsync(CancellationToken cancellationToken) =>
                    Q.All(context).CountAsync(cancellationToken);
            }
            """;

        FindNoteRowQueryCallSites("Digest", source).ShouldBe(
            [$"Digest.{NoteRowQueryImport}", $"Digest.{NoteRowQueryImport}", $"Digest.{NoteRowQueryImport}", $"Digest.{NoteRowQueryImport}"]);
    }

    [Test]
    public void The_note_join_guard_ignores_an_import_of_another_type_and_a_commented_import()
    {
        const string source = """
            using static Klacks.Distill.Api.Infrastructure.Repositories.NoteRowQueryHelpers;
            using Rows = Klacks.Distill.Api.Infrastructure.Repositories.OtherNoteRowQuery;
            // using static Klacks.Distill.Api.Infrastructure.Repositories.NoteRowQuery;

            public sealed class Digest
            {
            }
            """;

        FindNoteRowQueryCallSites("Digest", source).ShouldBeEmpty();
    }

    [Test]
    public void The_guard_reports_an_expression_bodied_query_without_the_filter()
    {
        const string source = """
            public sealed class Digest(DistillDbContext context)
            {
                public Task<List<MessageRef>> ForModelAsync(CancellationToken cancellationToken) =>
                    context.MessageRefs.Where(message => message.State == ProcessingState.Distilled).ToListAsync(cancellationToken);
            }
            """;

        FindUnfilteredQueries("Digest", source).ShouldBe(["Digest.ForModelAsync"]);
    }

    [Test]
    public void The_guard_reports_a_block_bodied_query_without_the_filter_and_accepts_one_with_it()
    {
        const string source = """
            public sealed class Digest(DistillDbContext context)
            {
                public async Task<int> FilteredAsync(CancellationToken cancellationToken)
                {
                    return await context.MessageRefs.AiEligible().CountAsync(cancellationToken);
                }

                private async Task<int> UnfilteredAsync(CancellationToken cancellationToken)
                {
                    var rows = from message in context.MessageRefs select message;
                    return await rows.CountAsync(cancellationToken);
                }
            }
            """;

        FindUnfilteredQueries("Digest", source).ShouldBe(["Digest.UnfilteredAsync"]);
    }

    [Test]
    public void The_guard_ignores_the_db_set_declaration_and_methods_on_the_allow_list()
    {
        const string source = """
            public class DistillDbContext
            {
                public DbSet<MessageRef> MessageRefs => Set<MessageRef>();
            }

            public sealed class MessageRepository(DistillDbContext context)
            {
                public Task<MessageRef?> FindRefAsync(Guid accountId, string externalId, CancellationToken cancellationToken) =>
                    context.MessageRefs.FirstOrDefaultAsync(message => message.ExternalId == externalId, cancellationToken);
            }
            """;

        FindUnfilteredQueries("MessageRepository", source).ShouldBeEmpty();
    }

    private static IReadOnlyList<string> FindUnfilteredQueries(string fileName, string source)
    {
        var members = MemberDeclaration().Matches(source).ToList();
        var offenders = new List<string>();
        foreach (Match usage in MessageRefsUsage().Matches(source))
        {
            var member = members.LastOrDefault(declaration => declaration.Index < usage.Index);
            if (member is null)
            {
                continue;
            }

            var next = members.FirstOrDefault(declaration => declaration.Index > member.Index);
            var body = source[member.Index..(next?.Index ?? source.Length)];
            var name = $"{fileName}.{member.Groups["name"].Value}";
            if (!body.Contains(EligibleFilter, StringComparison.Ordinal) && !AllowedMethods.ContainsKey(name) && !offenders.Contains(name))
            {
                offenders.Add(name);
            }
        }

        return offenders;
    }

    private static IReadOnlyList<string> FindNoteRowQueryCallSites(string fileName, string source)
    {
        var code = DocumentationOrLineComment().Replace(source, string.Empty);
        var members = MemberDeclaration().Matches(code).ToList();
        var sites = NoteRowQueryImportDirective().Matches(code).Select(_ => $"{fileName}.{NoteRowQueryImport}").ToList();
        foreach (Match usage in NoteRowQueryUsage().Matches(code))
        {
            var member = members.LastOrDefault(declaration => declaration.Index < usage.Index);
            sites.Add(member is null ? $"{fileName}.<outside a member>" : $"{fileName}.{member.Groups["name"].Value}");
        }

        return sites;
    }

    private static bool IsUnder(string root, string path, string folder) =>
        Path.GetRelativePath(root, path).StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.Ordinal);

    [Test]
    public void The_guard_reports_a_query_through_the_generic_set_without_the_filter()
    {
        const string source = """
            public sealed class Digest(DistillDbContext context)
            {
                public Task<int> CountAsync(CancellationToken cancellationToken) =>
                    context.Set<MessageRef>().CountAsync(cancellationToken);
            }
            """;

        FindUnfilteredQueries("Digest", source).ShouldBe(["Digest.CountAsync"]);
    }

    [Test]
    public void No_entity_reaches_message_references_through_a_navigation_property()
    {
        var navigations = typeof(Klacks.Distill.Api.Domain.Models.MessageRef).Assembly.GetTypes()
            .Where(type => type.Namespace == typeof(Klacks.Distill.Api.Domain.Models.MessageRef).Namespace)
            .SelectMany(type => type.GetProperties())
            .Where(property => property.PropertyType == typeof(Klacks.Distill.Api.Domain.Models.MessageRef)
                || property.PropertyType.GetInterfaces().Any(contract => contract.IsGenericType
                    && contract.GetGenericTypeDefinition() == typeof(IEnumerable<>)
                    && contract.GetGenericArguments()[0] == typeof(Klacks.Distill.Api.Domain.Models.MessageRef)))
            .Select(property => $"{property.DeclaringType!.Name}.{property.Name}")
            .ToList();

        navigations.ShouldBeEmpty(
            "A navigation property to MessageRef would let a query reach references without AiEligible(), and this scan cannot see it.");
    }

    [GeneratedRegex(@"\bNoteRowQuery\.")]
    private static partial Regex NoteRowQueryUsage();

    [GeneratedRegex(@"^[ \t]*(?:global\s+)?using\s+(?:static\s+|\w+\s*=\s*)(?:global::)?(?:[\w.]+\.)?NoteRowQuery\s*;", RegexOptions.Multiline)]
    private static partial Regex NoteRowQueryImportDirective();

    [GeneratedRegex(@"//.*$", RegexOptions.Multiline)]
    private static partial Regex DocumentationOrLineComment();

    [GeneratedRegex(@"(?<![\w<])MessageRefs\b(?!\s*=>\s*Set<)|(?<!=>\s*)\bSet<MessageRef>\s*\(")]
    private static partial Regex MessageRefsUsage();

    [GeneratedRegex(
        @"^[ \t]*(?:(?:public|private|internal|protected|static|async|override|virtual|sealed|new|partial)\s+)+[\w<>\[\],.?() ]+?\s+(?<name>\w+)\s*(?:<[^>()]*>)?\s*\(",
        RegexOptions.Multiline)]
    private static partial Regex MemberDeclaration();
}
