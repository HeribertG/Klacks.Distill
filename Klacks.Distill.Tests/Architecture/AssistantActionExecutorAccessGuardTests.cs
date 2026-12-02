// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// The executor is the only writer of an action, so only a fixed set of files may reach it: the proposer (direct actions), the turn
/// service (the owner's bound yes), the action routes (confirm and undo), the holder <c>AssistantTurnActions</c> that hands it to
/// those two, and the composition root. Naming <c>AssistantActionExecutor</c> or <c>AssistantTurnActions</c> anywhere else in the
/// API, in particular in a skill, fails. Documentation and comment lines are skipped. Proven by bad samples. Limit: a name scan; it
/// does not see an executor fetched by reflection or a service locator.
/// </summary>
[TestFixture]
public class AssistantActionExecutorAccessGuardTests
{
    private static readonly string[] GuardedNames = ["AssistantActionExecutor", "AssistantTurnActions"];

    private static readonly string[] AllowedFiles =
    [
        "AssistantActionExecutor.cs", "AssistantActionProposer.cs", "AssistantTurnActions.cs", "AssistantTurnService.cs",
        "AssistantActionsController.cs", "Program.cs",
    ];

    [Test]
    public void Only_the_allowed_files_reach_the_executor()
    {
        var files = RepositoryPaths.ApiSourceFiles();

        files.ShouldNotBeEmpty();
        files.Where(path => !AllowedFiles.Contains(Path.GetFileName(path)))
            .SelectMany(path => Violations(File.ReadAllText(path)).Select(name => $"{Path.GetFileName(path)}: {name}"))
            .ShouldBeEmpty();
    }

    [Test]
    public void Every_allowed_file_exists()
    {
        var names = RepositoryPaths.ApiSourceFiles().Select(Path.GetFileName).ToHashSet();

        AllowedFiles.ShouldAllBe(name => names.Contains(name));
    }

    [TestCase("public sealed class SneakySkill(AssistantActionExecutor executor) : IAssistantSkill", "AssistantActionExecutor")]
    [TestCase("var run = services.GetRequiredService<AssistantTurnActions>().Executor;", "AssistantTurnActions")]
    public void The_guard_detects(string source, string name)
    {
        Violations(source).ShouldContain(name);
    }

    [Test]
    public void The_guard_leaves_documentation_and_longer_names_alone()
    {
        Violations("/// <summary>Not the AssistantActionExecutor.</summary>\n// AssistantTurnActions\nAssistantActionExecutorTests x;")
            .ShouldBeEmpty();
    }

    private static List<string> Violations(string source)
    {
        var code = string.Join('\n', source.Split('\n').Where(line => !line.TrimStart().StartsWith("//", StringComparison.Ordinal)));
        return GuardedNames.Where(name => ContainsWord(code, name)).ToList();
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
