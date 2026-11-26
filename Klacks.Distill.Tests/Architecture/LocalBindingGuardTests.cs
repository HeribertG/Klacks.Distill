// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

[TestFixture]
public class LocalBindingGuardTests
{
    private const string SchemeSeparator = "://";
    private const char UrlListSeparator = ';';

    private static readonly string[] UrlKeys = ["Urls", "Url", "applicationUrl", "ASPNETCORE_URLS", "DOTNET_URLS"];

    private static readonly string[] PortKeys =
        ["ASPNETCORE_HTTP_PORTS", "ASPNETCORE_HTTPS_PORTS", "DOTNET_HTTP_PORTS", "DOTNET_HTTPS_PORTS", "HTTP_PORTS", "HTTPS_PORTS"];

    private static readonly string[] LoopbackHosts = ["127.0.0.1", "localhost"];

    private static readonly string[] ProgrammaticBindingTokens = ["UseUrls(", "ListenAnyIP("];

    private static readonly JsonDocumentOptions JsonOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    [Test]
    public void The_api_project_configures_only_loopback_urls()
    {
        var offenders = ConfigurationFiles()
            .SelectMany(path => FindViolations(File.ReadAllText(path)).Select(violation => $"{Path.GetFileName(path)}: {violation}"))
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [Test]
    public void The_binding_is_stated_explicitly_in_appsettings_json()
    {
        var appsettings = Path.Combine(RepositoryPaths.ApiRoot(), "appsettings.json");

        using var document = JsonDocument.Parse(File.ReadAllText(appsettings), JsonOptions);

        document.RootElement.TryGetProperty("Urls", out var urls).ShouldBeTrue();
        urls.GetString().ShouldNotBeNullOrWhiteSpace();
    }

    [Test]
    public void No_source_file_binds_programmatically()
    {
        var offenders = RepositoryPaths.ApiSourceFiles()
            .SelectMany(path => ProgrammaticBindingTokens
                .Where(token => File.ReadAllText(path).Contains(token, StringComparison.Ordinal))
                .Select(token => $"{RepositoryPaths.Relative(path)}: {token}"))
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [TestCase("""{"Urls":"http://0.0.0.0:5080"}""")]
    [TestCase("""{"Urls":"http://*:5080"}""")]
    [TestCase("""{"Urls":"http://+:5080"}""")]
    [TestCase("""{"Urls":"http://[::]:5080"}""")]
    [TestCase("""{"Urls":"http://192.168.1.20:5080"}""")]
    [TestCase("""{"Urls":"http://127.0.0.1:5080;http://0.0.0.0:5081"}""")]
    [TestCase("""{"Urls":"http://example.org:5080"}""")]
    [TestCase("""{"profiles":{"https":{"applicationUrl":"https://localhost:7198;http://0.0.0.0:5025"}}}""")]
    [TestCase("""{"Kestrel":{"Endpoints":{"Http":{"Url":"http://0.0.0.0:80"}}}}""")]
    [TestCase("""{"profiles":{"http":{"environmentVariables":{"ASPNETCORE_URLS":"http://+:80"}}}}""")]
    [TestCase("""{"profiles":{"http":{"environmentVariables":{"ASPNETCORE_HTTP_PORTS":"8080"}}}}""")]
    public void The_guard_detects_a_binding_beyond_loopback(string json)
    {
        FindViolations(json).ShouldNotBeEmpty();
    }

    [TestCase("""{"Urls":"http://127.0.0.1:5080"}""")]
    [TestCase("""{"Urls":"http://localhost:5000;http://127.0.0.1:5001"}""")]
    [TestCase("""{"$schema":"https://json.schemastore.org/launchsettings.json","profiles":{"http":{"commandName":"Project"}}}""")]
    public void The_guard_accepts_loopback_bindings(string json)
    {
        FindViolations(json).ShouldBeEmpty();
    }

    private static IEnumerable<string> ConfigurationFiles()
    {
        var root = RepositoryPaths.ApiRoot();
        return Directory.EnumerateFiles(root, "appsettings*.json", SearchOption.TopDirectoryOnly)
            .Append(Path.Combine(root, "Properties", "launchSettings.json"))
            .Where(File.Exists);
    }

    private static List<string> FindViolations(string json)
    {
        using var document = JsonDocument.Parse(json, JsonOptions);
        var violations = new List<string>();
        Visit(document.RootElement, violations);
        return violations;
    }

    private static void Visit(JsonElement element, List<string> violations)
    {
        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                Visit(item, violations);
            }

            return;
        }

        if (element.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        foreach (var property in element.EnumerateObject())
        {
            if (PortKeys.Contains(property.Name, StringComparer.OrdinalIgnoreCase))
            {
                violations.Add($"{property.Name} binds every interface");
            }
            else if (UrlKeys.Contains(property.Name, StringComparer.OrdinalIgnoreCase) && property.Value.ValueKind == JsonValueKind.String)
            {
                violations.AddRange(NonLoopbackUrls(property.Value.GetString() ?? string.Empty).Select(url => $"{property.Name}: {url}"));
            }

            Visit(property.Value, violations);
        }
    }

    private static IEnumerable<string> NonLoopbackUrls(string value) =>
        value.Split(UrlListSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(url => !LoopbackHosts.Contains(HostOf(url), StringComparer.OrdinalIgnoreCase));

    private static string HostOf(string url)
    {
        var schemeEnd = url.IndexOf(SchemeSeparator, StringComparison.Ordinal);
        var authority = schemeEnd < 0 ? url : url[(schemeEnd + SchemeSeparator.Length)..];
        var authorityEnd = authority.IndexOf('/');
        if (authorityEnd >= 0)
        {
            authority = authority[..authorityEnd];
        }

        if (authority.StartsWith('['))
        {
            return authority;
        }

        var portStart = authority.LastIndexOf(':');
        return portStart < 0 ? authority : authority[..portStart];
    }
}
