// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Tests.Architecture;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// Pins what the owner and the web UI rely on in the Hacker News documents: the create route with its statuses, the three error
/// values and their UI keys, the Hacker News values of the account and note lists, the test kind, the setup guide with the rule that
/// an account needs public activity first, and the README line.
/// </summary>
[TestFixture]
public class HackerNewsDocsTests
{
    private const string DocsFolder = "docs";
    private const string ApiDocument = "api.md";
    private const string SetupDocument = "hacker-news-setup.md";
    private const string ReadmeDocument = "README.md";
    private const string CreateRoute = "/api/hacker-news-accounts";

    private static string Root => Path.GetDirectoryName(RepositoryPaths.ApiRoot())!;

    private static string Read(params string[] parts) => File.ReadAllText(Path.Combine([Root, .. parts]));

    private static string LineStartingWith(string text, string prefix) =>
        text.Split('\n').Single(line => line.StartsWith(prefix, StringComparison.Ordinal));

    [Test]
    public void The_api_document_names_the_route_the_three_errors_and_the_values()
    {
        var api = Read(DocsFolder, ApiDocument);

        var create = LineStartingWith(api, "| POST | `" + CreateRoute + "`");
        foreach (var status in new[] { "**201** `{ accountId, userName }`", "**400**", "**413**", "**422**", "**424**", "**502**", "**500**" })
        {
            create.ShouldContain(status);
        }

        api.ShouldContain("`HackerNewsUnavailable`");
        api.ShouldContain("`HackerNewsTimeLimit`");
        api.ShouldContain("`HackerNewsUserGone`");
        api.ShouldContain("last-error.hacker-news-unavailable");
        api.ShouldContain("last-error.hacker-news-time-limit");
        api.ShouldContain("last-error.hacker-news-user-gone");
        api.ShouldContain("`HackerNewsUserNotFound`");
        api.ShouldContain("### Hacker News");
        api.ShouldContain("https://news.ycombinator.com/item?id=<reply id>");
        var accounts = LineStartingWith(api, "| GET | `/api/source-accounts` | – | 200 `[{ id");
        accounts.ShouldContain("\"PublicProfile\"");
        accounts.ShouldContain("\"HackerNews\"");
        LineStartingWith(api, "`NoteListItem`").ShouldContain("`HackerNews`");
        LineStartingWith(api, "- **413**").ShouldContain("`POST " + CreateRoute + "`");
        LineStartingWith(api, "- **500 when the configured time zone is invalid**").ShouldContain("`POST " + CreateRoute + "`");
    }

    [Test]
    public void The_setup_document_exists_and_names_the_public_activity_rule()
    {
        var setup = Read(DocsFolder, SetupDocument);

        setup.ShouldContain("mindestens einen Kommentar oder Beitrag");
        setup.ShouldContain("Gross- und Kleinschreibung");
        setup.ShouldContain("424");
        setup.ShouldContain("HackerNewsUserGone");
        setup.ShouldContain("HackerNewsUnavailable");
        setup.ShouldContain("HackerNewsTimeLimit");
        setup.ShouldContain("15 Tage");
        Read(ReadmeDocument).ShouldContain("[`docs/hacker-news-setup.md`](docs/hacker-news-setup.md)");
    }
}
