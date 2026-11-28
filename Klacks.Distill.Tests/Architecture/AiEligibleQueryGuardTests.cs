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
/// caught either: raw SQL against <c>message_ref</c>, which the code does not use outside tests and migrations.
/// </summary>
[TestFixture]
public partial class AiEligibleQueryGuardTests
{
    private const string ApplicationFolder = "Application";
    private const string InfrastructureFolder = "Infrastructure";
    private const string EligibleFilter = "AiEligible()";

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
        ["MessageRepository.ListLinkSourcesAsync"] =
            "open links of the note list for the UI: display only, never model-facing; excluded rows need their link as well",
        ["NoteRowQuery.All"] =
            "the note join of the UI list, its counts and the owner's own done and kept-open facts: display only, never model-facing",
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

    [GeneratedRegex(@"(?<![\w<])MessageRefs\b(?!\s*=>\s*Set<)|(?<!=>\s*)\bSet<MessageRef>\s*\(")]
    private static partial Regex MessageRefsUsage();

    [GeneratedRegex(
        @"^[ \t]*(?:(?:public|private|internal|protected|static|async|override|virtual|sealed|new|partial)\s+)+[\w<>\[\],.?() ]+?\s+(?<name>\w+)\s*(?:<[^>()]*>)?\s*\(",
        RegexOptions.Multiline)]
    private static partial Regex MemberDeclaration();
}
