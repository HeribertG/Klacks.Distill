// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// The MCP code never asks which model the owner's assistant uses: no file under <c>Application/Mcp</c> or <c>Presentation/Mcp</c> and no
/// file under <c>Infrastructure</c> whose name starts with <c>Mcp</c> or <c>IMcp</c> names the assistant's model resolver or the provider
/// factory, because the resolver switches the masking off for a local model and an MCP result always goes to a foreign tool. Documentation lines are skipped. Proven by a bad sample; the
/// behaviour is pinned in <c>McpSessionFactoryTests</c>.
/// </summary>
[TestFixture]
public class McpMaskingGuardTests
{
    private const string InfrastructureFolder = "Infrastructure/";

    private static readonly string[] McpFolders = ["Application/Mcp/", "Presentation/Mcp/"];

    private static readonly string[] InfrastructureNamePrefixes = ["Mcp", "IMcp"];

    private static readonly string[] ForbiddenNames = ["IAssistantLlmResolver", "AssistantLlmResolver", "ILlmProviderFactory"];

    [Test]
    public void No_mcp_file_names_the_model_resolver_or_the_provider_factory()
    {
        var files = RepositoryPaths.ApiSourceFiles().Where(IsMcpFile).ToList();

        files.ShouldContain(path => Path.GetFileName(path) == "McpSessionFactory.cs");
        files.ShouldContain(path => Path.GetFileName(path) == "McpTokenRepository.cs");
        files.ShouldContain(path => Path.GetFileName(path) == "McpCallLogSweeper.cs");
        files.SelectMany(path => Violations(File.ReadAllText(path)).Select(name => $"{Path.GetFileName(path)}: {name}")).ShouldBeEmpty();
    }

    [Test]
    public void The_guard_detects_the_resolver_in_code()
    {
        Violations("public sealed class McpX(IAssistantLlmResolver resolver)").ShouldBe(["IAssistantLlmResolver", "AssistantLlmResolver"]);
        Violations("var factory = services.GetRequiredService<ILlmProviderFactory>();").ShouldBe(["ILlmProviderFactory"]);
    }

    [Test]
    public void The_guard_leaves_documentation_alone()
    {
        Violations("/// <summary>Unlike the AssistantLlmResolver, this never looks at the model.</summary>").ShouldBeEmpty();
    }

    private static bool IsMcpFile(string path)
    {
        var relative = RepositoryPaths.Relative(path).Replace('\\', '/');
        var name = Path.GetFileName(path);
        return McpFolders.Any(folder => relative.StartsWith(folder, StringComparison.Ordinal))
            || (relative.StartsWith(InfrastructureFolder, StringComparison.Ordinal)
                && InfrastructureNamePrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal)));
    }

    private static List<string> Violations(string source)
    {
        var code = string.Join('\n', source.Split('\n').Where(line => !line.TrimStart().StartsWith("//", StringComparison.Ordinal)));
        return ForbiddenNames.Where(name => code.Contains(name, StringComparison.Ordinal)).ToList();
    }
}
