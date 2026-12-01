// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

[TestFixture]
public class MastodonScopeRuleTests
{
    [TestCase("read")]
    [TestCase("read:notifications")]
    [TestCase("read:accounts")]
    [TestCase("profile")]
    public void Read_scopes_and_profile_are_read_only(string scope) => MastodonScopeRule.IsReadOnly(scope).ShouldBeTrue();

    [TestCase("write")]
    [TestCase("write:statuses")]
    [TestCase("follow")]
    [TestCase("push")]
    [TestCase("admin:read")]
    [TestCase("admin:write:accounts")]
    [TestCase("read:")]
    [TestCase("read:a:b")]
    [TestCase("read:Notifications")]
    [TestCase("READ")]
    [TestCase("readonly")]
    [TestCase("")]
    public void Write_follow_push_admin_and_unknown_scopes_are_not(string scope) => MastodonScopeRule.IsReadOnly(scope).ShouldBeFalse();

    [Test]
    public void Writable_scopes_lists_only_the_offenders_once()
    {
        var writable = MastodonScopeRule.WritableScopes(["read:notifications", "profile", "write", "follow", "write", "read"]);

        writable.ShouldBe(["follow", "write"]);
    }

    [Test]
    public void Writable_scopes_of_a_read_only_set_is_empty() =>
        MastodonScopeRule.WritableScopes(["read:notifications", "profile"]).ShouldBeEmpty();

    [TestCase("write<script>alert(1)</script>")]
    [TestCase("write\nread")]
    [TestCase("write‮read")]
    [TestCase("notAScopeOfMastodon")]
    public void A_hostile_scope_string_is_never_echoed(string hostile) =>
        MastodonScopeRule.WritableScopes([hostile]).ShouldBe([MastodonScopeRule.OtherScope]);

    [Test]
    public void A_scope_of_500_characters_is_never_echoed() =>
        MastodonScopeRule.WritableScopes([new string('w', 500)]).ShouldBe([MastodonScopeRule.OtherScope]);

    [Test]
    public void Several_unknown_scopes_collapse_to_one_other()
    {
        MastodonScopeRule.WritableScopes(["hostile-one", "hostile-two"]).ShouldBe([MastodonScopeRule.OtherScope]);
    }

    [Test]
    public void At_most_ten_scopes_are_reported()
    {
        var registered = new[]
        {
            "write", "write:accounts", "write:blocks", "write:bookmarks", "write:conversations", "write:favourites",
            "write:filters", "write:follows", "write:lists", "write:media", "write:mutes", "write:notifications",
        };

        MastodonScopeRule.WritableScopes(registered).Count.ShouldBe(MastodonScopeRule.MaxReportedScopes);
    }

    [Test]
    public void Split_trims_and_drops_empty_entries()
    {
        MastodonScopeRule.Split("  read:notifications   profile  read:notifications ").ShouldBe(["read:notifications", "profile"]);
        MastodonScopeRule.Split(null).ShouldBeEmpty();
        MastodonScopeRule.Split("   ").ShouldBeEmpty();
    }

    [Test]
    public void The_three_reported_scope_names_are_fixed()
    {
        MastodonScopeRule.NotificationsScope.ShouldBe("read:notifications");
        MastodonScopeRule.IdentityScope.ShouldBe("profile");
        MastodonScopeRule.LegacyIdentityScope.ShouldBe("read:accounts");
    }
}
