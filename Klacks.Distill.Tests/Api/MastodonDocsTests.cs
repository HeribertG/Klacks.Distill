// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Tests.Architecture;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// Pins what the owner and the web UI rely on in the Mastodon documents: both routes, the three error values, the Mastodon values of
/// the account and note lists, the two body-limit and time-zone lists of the general rules, the two statements that stay unverified
/// until the supervised run, the setup guide with its scopes and the README line.
/// </summary>
[TestFixture]
public class MastodonDocsTests
{
    private const string DocsFolder = "docs";
    private const string ApiDocument = "api.md";
    private const string SetupDocument = "mastodon-setup.md";
    private const string ReadmeDocument = "README.md";
    private const string CreateRoute = "/api/mastodon-accounts";
    private const string RenewRoute = "/api/mastodon-accounts/{id}/token";
    private const string Unverified = "unverified until the supervised run";

    private static string Root => Path.GetDirectoryName(RepositoryPaths.ApiRoot())!;

    private static string Api => File.ReadAllText(Path.Combine(Root, DocsFolder, ApiDocument));

    private static string LineStartingWith(string text, string prefix) =>
        text.Split('\n').Single(line => line.StartsWith(prefix, StringComparison.Ordinal));

    [Test]
    public void The_api_document_names_both_mastodon_routes_and_the_three_error_values()
    {
        var api = Api;

        api.ShouldContain("| POST | `" + CreateRoute + "`");
        api.ShouldContain("| PUT | `" + RenewRoute + "`");
        api.ShouldContain("`MastodonRateLimited`");
        api.ShouldContain("`MastodonUnavailable`");
        api.ShouldContain("`MastodonTimeLimit`");
        api.ShouldContain("last-error.mastodon-time-limit");
        api.ShouldContain("`MastodonItemTooLarge`");
        api.ShouldContain("last-error.mastodon-item-too-large");
    }

    [Test]
    public void The_api_document_lists_mastodon_in_the_kind_auth_kind_and_platform_values()
    {
        var api = Api;

        var accounts = LineStartingWith(api, "| GET | `/api/source-accounts` | – | 200 `[{ id");
        accounts.ShouldContain("\"MastodonToken\"");
        accounts.ShouldContain("\"Mastodon\"");
        LineStartingWith(api, "`NoteListItem`").ShouldContain("`Mastodon`");
        api.ShouldContain("`MastodonMissingScope`");
    }

    [Test]
    public void The_api_document_lists_the_mastodon_routes_in_the_body_limit_and_the_invalid_time_zone_lists()
    {
        var api = Api;

        var bodyLimit = LineStartingWith(api, "- **413** for a session route body over 16 KB");
        bodyLimit.ShouldContain("`POST " + CreateRoute + "`");
        bodyLimit.ShouldContain("`PUT " + RenewRoute + "`");
        var timeZone = LineStartingWith(api, "- **500 when the configured time zone is invalid**");
        timeZone.ShouldContain("`POST " + CreateRoute + "`");
        timeZone.ShouldContain("`PUT " + RenewRoute + "`");
    }

    [Test]
    public void The_api_document_marks_the_list_order_and_the_link_route_as_unverified()
    {
        var api = Api;

        api.ShouldContain("order of a `min_id` page (" + Unverified + ")");
        api.ShouldContain("`/web/statuses/<id>` route (" + Unverified + ")");
    }

    [Test]
    public void The_setup_document_exists_and_names_the_two_scopes_and_the_fallback_scope()
    {
        var path = Path.Combine(Root, DocsFolder, SetupDocument);

        File.Exists(path).ShouldBeTrue();
        var setup = File.ReadAllText(path);
        setup.ShouldContain("`read:notifications`");
        setup.ShouldContain("`profile`");
        setup.ShouldContain("`read:accounts`");
        setup.ShouldContain("du ");
        setup.ShouldNotContain("Ihnen");
        setup.ShouldNotContain("Ihre ");
    }

    [Test]
    public void The_documents_say_that_unproven_read_only_scopes_are_reported()
    {
        var setup = string.Join(' ', File.ReadAllText(Path.Combine(Root, DocsFolder, SetupDocument)).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

        Api.ShouldContain("`scopesProven`");
        setup.ShouldContain("scopesProven");
        setup.ShouldContain("Distill schreibt nie, kann aber nicht beweisen, dass dieser Schlüssel nur lesen darf");
    }

    [Test]
    public void The_readme_points_to_the_setup_document()
    {
        File.ReadAllText(Path.Combine(Root, ReadmeDocument)).ShouldContain("docs/" + SetupDocument);
    }
}
