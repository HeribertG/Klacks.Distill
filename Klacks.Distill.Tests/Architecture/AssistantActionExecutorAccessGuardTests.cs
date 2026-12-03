// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// The executor is the only writer of an action, so only the action service and the composition root may name it; the action service
/// (its interface and its class) may only be named by the proposer, the action steps of a turn, the action routes and the composition
/// root. Naming a guarded type anywhere else in the API, in particular in a skill, fails. Documentation and comment lines are skipped.
/// Proven by bad samples. Limit: a name scan; it does not see a type fetched by reflection or a service locator.
/// </summary>
[TestFixture]
public class AssistantActionExecutorAccessGuardTests
{
    private static readonly Dictionary<string, string[]> AllowedFilesByName = new(StringComparer.Ordinal)
    {
        ["AssistantActionExecutor"] = ["AssistantActionExecutor.cs", "AssistantActionService.cs", "Program.cs"],
        ["AssistantActionService"] = ["AssistantActionService.cs", "Program.cs"],
        ["IAssistantActionService"] =
        [
            "IAssistantActionService.cs", "AssistantActionService.cs", "AssistantActionProposer.cs", "AssistantTurnActionSteps.cs",
            "AssistantActionsController.cs", "Program.cs",
        ],
    };

    [Test]
    public void Only_the_allowed_files_reach_the_executor_and_the_action_service()
    {
        var files = RepositoryPaths.ApiSourceFiles();

        files.ShouldNotBeEmpty();
        files.SelectMany(path => Violations(File.ReadAllText(path))
                .Where(name => !AllowedFilesByName[name].Contains(Path.GetFileName(path)))
                .Select(name => $"{Path.GetFileName(path)}: {name}"))
            .ShouldBeEmpty();
    }

    [Test]
    public void Every_allowed_file_exists()
    {
        var names = RepositoryPaths.ApiSourceFiles().Select(Path.GetFileName).ToHashSet();

        AllowedFilesByName.Values.SelectMany(files => files).ShouldAllBe(name => names.Contains(name));
    }

    [TestCase("public sealed class SneakySkill(AssistantActionExecutor executor) : IAssistantSkill", "AssistantActionExecutor")]
    [TestCase("var run = services.GetRequiredService<AssistantActionExecutor>();", "AssistantActionExecutor")]
    [TestCase("public sealed class SneakySkill(IAssistantActionService actions) : IAssistantSkill", "IAssistantActionService")]
    [TestCase("var run = services.GetRequiredService<AssistantActionService>();", "AssistantActionService")]
    public void The_guard_detects(string source, string name)
    {
        Violations(source).ShouldContain(name);
    }

    [Test]
    public void The_guard_leaves_documentation_and_longer_names_alone()
    {
        Violations("/// <summary>Not the AssistantActionExecutor.</summary>\n// IAssistantActionService\nAssistantActionExecutorTests x; AssistantActionServiceTests y;")
            .ShouldBeEmpty();
    }

    private static List<string> Violations(string source)
    {
        var code = string.Join('\n', source.Split('\n').Where(line => !line.TrimStart().StartsWith("//", StringComparison.Ordinal)));
        return AllowedFilesByName.Keys.Where(name => ContainsWord(code, name)).ToList();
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
