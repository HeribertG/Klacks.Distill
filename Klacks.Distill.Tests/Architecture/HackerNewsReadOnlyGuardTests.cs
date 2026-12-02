// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Klacks.Distill.Api.Infrastructure.HackerNews;
using Shouldly;
using static Klacks.Distill.Tests.Architecture.ReadOnlyClientGuardRules;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// The Hacker News-specific read-only guards: the client may call exactly the two templates, with GET, on the one fixed host; the only
/// host spelled in the Hacker News files is that host; no authorization or cookie header is set; only the link builder names the
/// public site; every <c>v0/</c> literal of the API source is one of the two templates; and no log call formats a name, an id, a title
/// or a text. The checks every read-only client shares run for Hacker News in <see cref="ReadOnlyClientGuardTests"/>. Every guard
/// that reads source text works on a function that takes the text, so each has a "detects" case with a deliberately bad sample.
/// </summary>
[TestFixture]
public partial class HackerNewsReadOnlyGuardTests
{
    private const string FirebaseHost = "hacker-news.firebaseio.com";
    private const string SiteHost = "news.ycombinator.com";
    private const string LinkBuilderFile = "HackerNewsNoteLinkBuilder.cs";
    private const int MinimumHackerNewsFiles = 10;

    private static readonly ReadOnlyClientGuardCase HackerNews = ReadOnlyClientGuardCases.HackerNews;

    [Test]
    public void The_client_may_call_exactly_the_two_templates_with_get_on_the_fixed_host_only()
    {
        HackerNewsApiPaths.Templates.ShouldBe(HackerNews.Templates, ignoreOrder: true);
        var allowList = HackerNewsApiPaths.AllowList;

        foreach (var path in new[] { "v0/user/pg.json", "v0/item/8863.json" })
        {
            allowList.IsAllowed(HttpMethod.Get, path).ShouldBeTrue(path);
            allowList.IsAllowed(HttpMethod.Post, path).ShouldBeFalse(path);
            allowList.IsAllowed(HttpMethod.Put, path).ShouldBeFalse(path);
            allowList.IsAllowed(HttpMethod.Delete, path).ShouldBeFalse(path);
        }

        foreach (var path in new[]
                 {
                     "v0/maxitem.json", "v0/updates.json", "v0/topstories.json", "v0/item/0.json", "v0/item/x.json", "v0/user/p g.json",
                     "v0/user/../item/1.json", "v0/user/pg", "v1/user/pg.json",
                 })
        {
            allowList.IsAllowed(HttpMethod.Get, path).ShouldBeFalse(path);
        }

        allowList.IsAllowedHost(FirebaseHost).ShouldBeTrue();
        foreach (var host in new[] { SiteHost, "hn.algolia.com", "hacker-news.firebaseio.com.evil.example", "HACKER-NEWS.FIREBASEIO.COM", "10.0.0.1" })
        {
            allowList.IsAllowedHost(host).ShouldBeFalse(host);
        }
    }

    [Test]
    public void The_guard_sees_the_hacker_news_files()
    {
        var names = FilesOf(HackerNews).Select(path => Path.GetFileName(path)).ToList();

        names.Count.ShouldBeGreaterThan(MinimumHackerNewsFiles);
        names.ShouldContain("HackerNewsChatReader.cs");
        names.ShouldContain("HackerNewsPass.cs");
        names.ShouldContain(LinkBuilderFile);
        names.ShouldContain("CreateHackerNewsAccountCommandHandler.cs");
    }

    [Test]
    public void The_only_host_literal_in_the_hacker_news_files_is_the_firebase_host()
    {
        var offenders = FilesOf(HackerNews)
            .Where(path => Path.GetFileName(path) != LinkBuilderFile)
            .SelectMany(path => ForeignHosts(File.ReadAllText(path)).Select(host => $"{RepositoryPaths.Relative(path)}: {host}"))
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [TestCase("var host = \"hn.algolia.com\";", "hn.algolia.com")]
    [TestCase("Send(\"https://news.ycombinator.com/login\");", "news.ycombinator.com")]
    [TestCase("const string Mirror = \"hacker-news.example.org\";", "hacker-news.example.org")]
    [TestCase("var mirror = \"hn.mirror.ch\";", "hn.mirror.ch")]
    [TestCase("Send(\"https://hackernews.de/item\");", "hackernews.de")]
    [TestCase("const string Proxy = \"hn-proxy.europa.eu\";", "hn-proxy.europa.eu")]
    public void The_guard_detects_a_foreign_host_literal(string source, string expected)
    {
        ForeignHosts(source).ShouldBe([expected]);
    }

    [Test]
    public void The_guard_accepts_the_firebase_host_and_ignores_comments()
    {
        ForeignHosts($"internal const string Host = \"{FirebaseHost}\";\n/// see \"hn.algolia.com\"\n// \"news.ycombinator.com\"").ShouldBeEmpty();
    }

    [Test]
    public void No_authorization_or_cookie_header_is_set_in_the_hacker_news_files()
    {
        var offenders = FilesOf(HackerNews)
            .Where(path => CredentialHeader().IsMatch(StripComments(File.ReadAllText(path))))
            .Select(RepositoryPaths.Relative)
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [TestCase("request.Headers.Authorization = new AuthenticationHeaderValue(\"Bearer\", token);")]
    [TestCase("request.Headers.Add(\"Cookie\", \"user=pg\");")]
    [TestCase("request.Headers.TryAddWithoutValidation(\"Authorization\", value);")]
    [TestCase("handler.CookieContainer = new CookieContainer();")]
    public void The_guard_detects_a_credential_header(string source)
    {
        CredentialHeader().IsMatch(source).ShouldBeTrue();
    }

    [Test]
    public void Only_the_link_builder_names_news_ycombinator_com()
    {
        var offenders = RepositoryPaths.ApiSourceFiles()
            .Where(path => Path.GetFileName(path) != LinkBuilderFile && NamesTheSite(File.ReadAllText(path)))
            .Select(RepositoryPaths.Relative)
            .ToList();

        offenders.ShouldBeEmpty();
        NamesTheSite(File.ReadAllText(PathOf(HackerNews, LinkBuilderFile))).ShouldBeTrue();
    }

    [TestCase("var login = \"https://news.ycombinator.com/login\";")]
    [TestCase("const string Vote = \"news.ycombinator.com/vote?id=\";")]
    public void The_guard_detects_the_site_named_outside_the_link_builder(string source)
    {
        NamesTheSite(source).ShouldBeTrue();
    }

    [Test]
    public void Every_v0_literal_is_one_of_the_two_templates()
    {
        var offenders = RepositoryPaths.ApiSourceFiles()
            .SelectMany(path => V0LiteralsOutsideTemplates(File.ReadAllText(path)).Select(literal => $"{RepositoryPaths.Relative(path)}: {literal}"))
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [TestCase("Send(\"v0/maxitem.json\");", "v0/maxitem.json")]
    [TestCase("const string Top = \"v0/topstories.json\";", "v0/topstories.json")]
    [TestCase("Send($\"v0/item/{id}.json?print=pretty\");", "v0/item/{id}.json?print=pretty")]
    public void The_guard_detects_a_v0_literal_outside_the_templates(string source, string expected)
    {
        V0LiteralsOutsideTemplates(source).ShouldBe([expected]);
    }

    [Test]
    public void No_log_call_in_the_hacker_news_files_formats_a_name_id_title_or_text()
    {
        var offenders = FilesOf(HackerNews)
            .SelectMany(path => LogViolations(File.ReadAllText(path)).Select(violation => $"{RepositoryPaths.Relative(path)}: {violation}"))
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [TestCase("logger.LogWarning(\"user {UserName} not found\", userName);", "{UserName}")]
    [TestCase("logger.LogInformation(\"reply {ItemId} read\", id);", "{ItemId}")]
    [TestCase("logger.LogInformation(\"story {Title} watched\", title);", "{Title}")]
    [TestCase("logger.LogInformation(\"reply {Text}\", text);", "{Text}")]
    public void The_guard_detects_a_log_call_that_formats_a_name_id_title_or_text(string source, string expected)
    {
        LogViolations(source).ShouldContain(violation => violation.Contains(expected, StringComparison.Ordinal));
    }

    private static IReadOnlyList<string> ForeignHosts(string source) =>
        HostLiteral().Matches(StripComments(source))
            .Select(match => match.Groups["host"].Value)
            .Where(host => !string.Equals(host, FirebaseHost, StringComparison.Ordinal))
            .ToList();

    private static bool NamesTheSite(string source) => StripComments(source).Contains(SiteHost, StringComparison.OrdinalIgnoreCase);

    private static IReadOnlyList<string> V0LiteralsOutsideTemplates(string source) =>
        V0Literal().Matches(StripComments(source))
            .Select(match => match.Groups["path"].Value)
            .Where(path => !HackerNews.Templates.Contains(path, StringComparer.Ordinal))
            .ToList();

    [GeneratedRegex("\"[^\"\\r\\n]*?(?<host>\\b[a-z0-9-]+(?:\\.[a-z0-9-]+)*\\.[a-z]{2,})\\b[^\"\\r\\n]*\"")]
    private static partial Regex HostLiteral();

    [GeneratedRegex(@"Headers\.Authorization\s*=|""Cookie""|""Authorization""|\bCookieContainer\b|\bAuthenticationHeaderValue\b")]
    private static partial Regex CredentialHeader();

    [GeneratedRegex("\"(?<path>v0/[^\"\\r\\n]*)\"")]
    private static partial Regex V0Literal();
}
