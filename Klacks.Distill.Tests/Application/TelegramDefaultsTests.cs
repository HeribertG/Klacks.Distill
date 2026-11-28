// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Tests.Architecture;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The bounds of the Telegram reader that only work together: a group is entered only while all its search calls are left, so the
/// calls reserved for the chats polled longest ago must hold one whole group search, or a group reached only through that turn could
/// never be searched. Each limit has its own constant: the connection test does not borrow the sign-in's call limit, and the wait of a
/// flood answer without seconds is not the library's retry threshold.
/// </summary>
[TestFixture]
public class TelegramDefaultsTests
{
    private const int ConnectionTestSeconds = 30;
    private const int DefaultFloodSeconds = 5;
    private const string RetryThreshold = "TelegramDefaults.FloodRetryThresholdSeconds";
    private const string LibraryClientFile = "ReadOnlyTelegramClient.cs";
    private const string ConstantsFile = "TelegramDefaults.cs";
    private const string AccountSessionFile = "TelegramAccountSession.cs";

    [Test]
    public void The_calls_reserved_for_the_chats_polled_longest_ago_hold_one_whole_group_search()
    {
        var reserved = TelegramDefaults.ReservedOldestPolledCalls;
        var groupSearch = TelegramDefaults.MaxSearchCallsPerGroupPerPass;

        reserved.ShouldBeGreaterThanOrEqualTo(groupSearch);
        TelegramDefaults.MaxPriorityCallsPerPass.ShouldBe(TelegramDefaults.MaxPeerCallsPerPass - reserved);
    }

    [Test]
    public void The_own_constants_keep_the_values_they_replaced()
    {
        TelegramDefaults.ConnectionTestTimeoutSeconds.ShouldBe(ConnectionTestSeconds);
        TelegramDefaults.DefaultFloodWaitSeconds.ShouldBe(DefaultFloodSeconds);
    }

    [Test]
    public void The_connection_test_uses_its_own_call_limit()
    {
        var source = File.ReadAllText(RepositoryPaths.ApiSourceFiles().Single(path => Path.GetFileName(path) == AccountSessionFile));

        source.ShouldNotContain("TelegramSignInRules.CallTimeoutSeconds");
        source.ShouldContain("TelegramDefaults.ConnectionTestTimeoutSeconds");
    }

    [Test]
    public void Only_the_library_client_uses_the_flood_retry_threshold()
    {
        var users = RepositoryPaths.ApiSourceFiles()
            .Where(path => Path.GetFileName(path) is not (LibraryClientFile or ConstantsFile))
            .Where(path => File.ReadAllText(path).Contains(RetryThreshold, StringComparison.Ordinal))
            .Select(RepositoryPaths.Relative)
            .ToList();

        users.ShouldBeEmpty();
    }
}
