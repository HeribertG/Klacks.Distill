// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Tests.Architecture;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// Pins what the owner and the web UI rely on in the Discourse documents: the four routes with their statuses, the three error values
/// and their UI keys, the Discourse values of the account and note lists, the test kind, the query rule with the required silent flag,
/// and the setup guide with the way to revoke the key in the forum, the five decisions and the refusal of forums without the code login.
/// </summary>
[TestFixture]
public class DiscourseDocsTests
{
    private const string DocsFolder = "docs";
    private const string ApiDocument = "api.md";
    private const string SetupDocument = "discourse-setup.md";
    private const string ReadmeDocument = "README.md";
    private const string StartRoute = "/api/discourse-accounts/authorisations";
    private const string RenewRoute = "/api/discourse-accounts/{accountId}/authorisations";
    private const string PollRoute = "/api/discourse-accounts/authorisations/{attemptId}/poll";
    private const string CancelRoute = "/api/discourse-accounts/authorisations/{attemptId}";

    private static string Root => Path.GetDirectoryName(RepositoryPaths.ApiRoot())!;

    private static string Read(params string[] parts) => File.ReadAllText(Path.Combine([Root, .. parts]));

    private static string LineStartingWith(string text, string prefix) =>
        text.Split('\n').Single(line => line.StartsWith(prefix, StringComparison.Ordinal));

    [Test]
    public void The_api_document_names_the_routes_the_three_errors_and_silent_true()
    {
        var api = Read(DocsFolder, ApiDocument);

        var start = LineStartingWith(api, "| POST | `" + StartRoute + "` |");
        foreach (var status in new[] { "**201**", "**400**", "**409**", "**413**", "**424**", "**429**", "**502**", "**500**", "notDiscourse", "noDeviceCode", "readScopeNotAllowed" })
        {
            start.ShouldContain(status);
        }

        var renew = LineStartingWith(api, "| POST | `" + RenewRoute + "` |");
        foreach (var status in new[] { "**201**", "**400**", "**404**", "**409**", "**424**", "**429**", "**502**" })
        {
            renew.ShouldContain(status);
        }

        var poll = LineStartingWith(api, "| POST | `" + PollRoute + "` |");
        foreach (var state in new[] { "pending", "created", "renewed", "denied", "expired", "alreadyExists", "wrongAccount", "scopeNotAllowed", "rateLimited", "failed", "**404**" })
        {
            poll.ShouldContain(state);
        }

        LineStartingWith(api, "| DELETE | `" + CancelRoute + "` |").ShouldContain("**204**");
        api.ShouldContain("`DiscourseUnavailable`");
        api.ShouldContain("`DiscourseRateLimited`");
        api.ShouldContain("`DiscourseTimeLimit`");
        api.ShouldContain("last-error.discourse-unavailable");
        api.ShouldContain("last-error.discourse-rate-limited");
        api.ShouldContain("last-error.discourse-time-limit");
        api.ShouldContain("### Discourse");
        api.ShouldContain("`silent=true`");
        api.ShouldContain("`recent` is never sent");
        api.ShouldContain("https://<forum host>/p/<post id>");
        var accounts = LineStartingWith(api, "| GET | `/api/source-accounts` | – | 200 `[{ id");
        accounts.ShouldContain("\"DiscourseUserApiKey\"");
        accounts.ShouldContain("\"Discourse\"");
        LineStartingWith(api, "`NoteListItem`").ShouldContain("`Discourse`");
        LineStartingWith(api, "- **413**").ShouldContain("`POST " + StartRoute + "`");
        LineStartingWith(api, "- **500 when the configured time zone is invalid**").ShouldContain("`POST " + StartRoute + "`");
    }

    [Test]
    public void The_setup_document_names_how_to_revoke_the_key()
    {
        var setup = Read(DocsFolder, SetupDocument);

        setup.ShouldContain("Klacks Distill (read-only)");
        setup.ShouldContain("«Sicherheit»");
        setup.ShouldContain("Du widerrufst den Schlüssel selbst");
        setup.ShouldContain("180 Tagen");
        setup.ShouldContain("DiscourseRateLimited");
        setup.ShouldContain("DiscourseTimeLimit");
        setup.ShouldContain("DiscourseUnavailable");
        setup.ShouldContain("noDeviceCode");
        setup.ShouldContain("readScopeNotAllowed");
        Read(ReadmeDocument).ShouldContain("[`docs/discourse-setup.md`](docs/discourse-setup.md)");
    }
}
