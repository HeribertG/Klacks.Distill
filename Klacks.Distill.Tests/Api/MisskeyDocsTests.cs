// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Tests.Architecture;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// Pins what the owner and the web UI rely on in the Misskey documents: the four routes with their statuses, the two refusal reasons
/// and the nine poll states, the Misskey values of the account and note lists, the two new test kinds, the three account errors and their
/// UI keys, the five time limits, the body rule with the required <c>markAsRead: false</c>, the meta 404 rule, the accepted limits and
/// the three deviations of the reader, and the setup guide with the way to remove the access on the server.
/// </summary>
[TestFixture]
public class MisskeyDocsTests
{
    private const string DocsFolder = "docs";
    private const string ApiDocument = "api.md";
    private const string SetupDocument = "misskey-setup.md";
    private const string ReadmeDocument = "README.md";
    private const string StartRoute = "/api/misskey-accounts/authorisations";
    private const string RenewRoute = "/api/misskey-accounts/{accountId}/authorisations";
    private const string PollRoute = "/api/misskey-accounts/authorisations/{attemptId}/poll";
    private const string CancelRoute = "/api/misskey-accounts/authorisations/{attemptId}";

    private static string Root => Path.GetDirectoryName(RepositoryPaths.ApiRoot())!;

    private static string Read(params string[] parts) => File.ReadAllText(Path.Combine([Root, .. parts]));

    private static string LineStartingWith(string text, string prefix) =>
        text.Split('\n').Single(line => line.StartsWith(prefix, StringComparison.Ordinal));

    [Test]
    public void The_api_document_names_the_routes_the_errors_and_mark_as_read_false()
    {
        var api = Read(DocsFolder, ApiDocument);

        var start = LineStartingWith(api, "| POST | `" + StartRoute + "` |");
        foreach (var status in new[] { "**201**", "**400**", "**409**", "**413**", "**424**", "**429**", "**502**", "**500**", "notMisskey", "tooOld", "404 on `api/meta` means \"no Misskey\"" })
        {
            start.ShouldContain(status);
        }

        var renew = LineStartingWith(api, "| POST | `" + RenewRoute + "` |");
        foreach (var status in new[] { "**201**", "**400**", "**404**", "**409**", "**424**", "**429**", "**502**" })
        {
            renew.ShouldContain(status);
        }

        var poll = LineStartingWith(api, "| POST | `" + PollRoute + "` |");
        foreach (var state in new[] { "pending", "created", "renewed", "expired", "alreadyExists", "wrongAccount", "missingPermission", "rateLimited", "failed", "**404**", "**There is no `denied`**" })
        {
            poll.ShouldContain(state);
        }

        LineStartingWith(api, "| DELETE | `" + CancelRoute + "` |").ShouldContain("**204**");
        api.ShouldContain("`MisskeyUnavailable`");
        api.ShouldContain("`MisskeyRateLimited`");
        api.ShouldContain("`MisskeyTimeLimit`");
        api.ShouldContain("`MisskeyChatUnavailable`");
        api.ShouldContain("last-error.misskey-unavailable");
        api.ShouldContain("last-error.misskey-rate-limited");
        api.ShouldContain("last-error.misskey-time-limit");
        api.ShouldContain("### Misskey");
        api.ShouldContain("**`markAsRead` is required and must be the literal `false`**");
        api.ShouldContain("https://<server host>/notes/<note id>");
        api.ShouldContain("https://<server host>/chat/messages/<message id>");
        var accounts = LineStartingWith(api, "| GET | `/api/source-accounts` | – | 200 `[{ id");
        accounts.ShouldContain("\"MisskeyToken\"");
        accounts.ShouldContain("\"Misskey\"");
        LineStartingWith(api, "`NoteListItem`").ShouldContain("`Misskey`");
        LineStartingWith(api, "- **413**").ShouldContain("`POST " + StartRoute + "`");
        LineStartingWith(api, "- **500 when the configured time zone is invalid**").ShouldContain("`POST " + StartRoute + "`");
    }

    [Test]
    public void The_api_document_counts_five_time_limits_with_the_Misskey_one()
    {
        var api = Read(DocsFolder, ApiDocument);

        var counts = LineStartingWith(api, "**What counts as a fetch failure.**");
        counts.ShouldContain("the five time limits `TelegramTimeLimit`, `MastodonTimeLimit`, `HackerNewsTimeLimit`, `DiscourseTimeLimit`, `MisskeyTimeLimit`");
        counts.ShouldNotContain("four time limits");
    }

    [Test]
    public void The_api_document_names_the_accepted_limits_and_the_deviations_of_the_reader()
    {
        var api = Read(DocsFolder, ApiDocument);

        api.ShouldContain("**Accepted limits of the authorisation.**");
        api.ShouldContain("an answer `ok: true` of the wrong shape uses the session up");
        api.ShouldContain("A token that is issued after a cancel, or after the deadline, is not stored and stays on the server");
        api.ShouldContain("**older unread items between W and the third page can be lost**");
        api.ShouldContain("**The chat is not asked in a pass whose notifications already filled the cap of 20 messages**");
        api.ShouldContain("The backlog counts as walked only after a first read whose **notification** walk reached its end");
        api.ShouldContain("one note, for the newest");
    }

    [Test]
    public void The_setup_document_names_how_to_remove_the_access()
    {
        var setup = Read(DocsFolder, SetupDocument);

        setup.ShouldContain("Klacks Distill (read-only)");
        setup.ShouldContain("autorisierten Anwendungen");
        setup.ShouldContain("Beim Neu-Verbinden bleibt der alte Zugang bestehen, bis du ihn dort entfernst");
        setup.ShouldContain("Abgelaufen oder abgelehnt");
        setup.ShouldContain("13.14.0");
        setup.ShouldContain("2025.4.0");
        setup.ShouldContain("MisskeyRateLimited");
        setup.ShouldContain("MisskeyTimeLimit");
        setup.ShouldContain("MisskeyUnavailable");
        setup.ShouldContain("MisskeyChatUnavailable");
        setup.ShouldContain("notMisskey");
        setup.ShouldContain("tooOld");
        Read(ReadmeDocument).ShouldContain("[`docs/misskey-setup.md`](docs/misskey-setup.md)");
    }
}
