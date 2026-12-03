// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// The model provider reaches the assistant through one door only: inside the assistant folders of the application and the domain, only
/// the resolver may name the provider factory or a concrete provider class, because only the resolver decides how a call is masked.
/// Another class that built or fetched a provider itself would send a request around the pseudonymisation. Documentation lines are
/// not code and are skipped. Proven by a bad sample.
/// </summary>
[TestFixture]
public class AssistantProviderAccessGuardTests
{
    private const string ResolverFile = "AssistantLlmResolver.cs";

    private static readonly string[] ScannedFolders = ["Application/Assistant/", "Domain/Services/Assistant/", "Application/Mcp/"];

    private static readonly string[] ForbiddenNames =
    [
        "ILlmProviderFactory", "LlmProviderFactory", "Infrastructure.Services.Assistant.Providers", "Infrastructure.Llm",
        "GenericOpenAICompatibleProvider", "AnthropicProvider", "OpenAIProvider", "GeminiProvider", "MistralProvider", "DeepSeekProvider",
    ];

    [Test]
    public void Only_the_resolver_names_the_factory_or_a_concrete_provider()
    {
        var files = RepositoryPaths.ApiSourceFiles()
            .Where(path => ScannedFolders.Any(folder => path.Replace('\\', '/').Contains(folder, StringComparison.Ordinal)))
            .ToList();

        files.ShouldNotBeEmpty();
        files.SelectMany(path => Violations(File.ReadAllText(path), Path.GetFileName(path)).Select(name => $"{Path.GetFileName(path)}: {name}"))
            .ShouldBeEmpty();
        files.ShouldContain(path => Path.GetFileName(path) == ResolverFile);
    }

    [Test]
    public void The_guard_detects_the_factory_in_another_file()
    {
        Violations("private readonly ILlmProviderFactory _factory;", "SomeService.cs").ShouldBe(["ILlmProviderFactory", "LlmProviderFactory"]);
    }

    [Test]
    public void The_guard_detects_a_concrete_provider_in_another_file()
    {
        Violations("var provider = new AnthropicProvider(client);", "SomeService.cs").ShouldBe(["AnthropicProvider"]);
    }

    [Test]
    public void The_guard_leaves_the_resolver_and_documentation_alone()
    {
        Violations("private readonly ILlmProviderFactory _factory;", ResolverFile).ShouldBeEmpty();
        Violations("/// <summary>Built by the LlmProviderFactory</summary>\n// uses AnthropicProvider", "SomeService.cs").ShouldBeEmpty();
    }

    private static List<string> Violations(string source, string fileName)
    {
        if (string.Equals(fileName, ResolverFile, StringComparison.Ordinal))
        {
            return [];
        }

        var code = string.Join('\n', source.Split('\n').Where(line => !line.TrimStart().StartsWith("//", StringComparison.Ordinal)));
        return ForbiddenNames.Where(name => code.Contains(name, StringComparison.Ordinal)).ToList();
    }
}
