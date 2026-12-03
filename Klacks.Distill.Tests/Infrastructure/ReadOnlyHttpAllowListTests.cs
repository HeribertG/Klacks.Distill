// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Klacks.Distill.Api.Infrastructure.Discourse;
using Klacks.Distill.Api.Infrastructure.HackerNews;
using Klacks.Distill.Api.Infrastructure.Mastodon;
using Klacks.Distill.Api.Infrastructure.Network;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class ReadOnlyHttpAllowListTests
{
    private const string ListPath = "api/v1/notifications";
    private const string OnePath = "api/v1/notifications/123";
    private const string MeTemplate = "api/v1/accounts/verify_credentials";
    private const string OneTemplate = "api/v1/notifications/{id}";
    private const string UserTemplate = "v0/user/{user}.json";
    private const string ItemTemplate = "v0/item/{item}.json";
    private const string PinnedHost = "pinned.example";
    private const string PostTemplate = "api/i/notifications";
    private const int BodyLimit = 1024;

    private const string IdPlaceholder = "{id}";

    private static readonly Func<string, bool> AnyHost = _ => true;

    private static ReadOnlyHttpAllowList Create(Func<string, bool>? isIdSegment = null) =>
        new(
            new[] { ListPath, MeTemplate, OneTemplate }.Select(template => new AllowedRoute(HttpMethod.Get, template)),
            new Dictionary<string, Func<string, bool>>(StringComparer.Ordinal)
            {
                [IdPlaceholder] = isIdSegment ?? (segment => segment.All(char.IsAsciiDigit)),
            },
            AnyHost);

    [TestCase(ListPath)]
    [TestCase(MeTemplate)]
    [TestCase(OnePath)]
    [TestCase("/api/v1/notifications")]
    public void Get_on_a_listed_path_passes(string path)
    {
        var list = Create();

        list.IsAllowed(HttpMethod.Get, path).ShouldBeTrue();
        Should.NotThrow(() => list.EnsureAllowed(HttpMethod.Get, path));
    }

    [Test]
    public void Every_method_but_get_is_refused_even_on_a_listed_path()
    {
        var list = Create();
        HttpMethod[] methods =
            [HttpMethod.Post, HttpMethod.Put, HttpMethod.Patch, HttpMethod.Delete, HttpMethod.Head, HttpMethod.Options, HttpMethod.Trace];

        foreach (var method in methods)
        {
            list.IsAllowed(method, ListPath).ShouldBeFalse(method.Method);
            list.IsAllowed(method, OnePath).ShouldBeFalse(method.Method);
            Should.Throw<ReadOnlyRequestRefusedException>(() => list.EnsureAllowed(method, ListPath));
        }
    }

    [TestCase("api/v1/notifications/clear")]
    [TestCase("api/v1/statuses")]
    [TestCase("api/v2/notifications")]
    [TestCase("oauth/revoke")]
    [TestCase("")]
    public void An_unlisted_path_is_refused(string path)
    {
        var list = Create();

        list.IsAllowed(HttpMethod.Get, path).ShouldBeFalse();
        Should.Throw<ReadOnlyRequestRefusedException>(() => list.EnsureAllowed(HttpMethod.Get, path));
    }

    [TestCase("api/v1/notifications?types[]=mention")]
    [TestCase("api/v1/notifications#top")]
    [TestCase("api/v1/notifications/12?x=1")]
    [TestCase("api/v1/notifications/12#x")]
    public void A_path_with_a_query_or_fragment_in_it_is_refused(string path) =>
        Create(_ => true).IsAllowed(HttpMethod.Get, path).ShouldBeFalse();

    [Test]
    public void An_id_segment_is_accepted_only_when_the_predicate_says_so()
    {
        Create().IsAllowed(HttpMethod.Get, "api/v1/notifications/12a").ShouldBeFalse();
        Create().IsAllowed(HttpMethod.Get, "api/v1/notifications/12").ShouldBeTrue();
        Create(_ => false).IsAllowed(HttpMethod.Get, OnePath).ShouldBeFalse();
        Create(_ => true).IsAllowed(HttpMethod.Get, "api/v1/notifications/anything").ShouldBeTrue();
    }

    [TestCase("api/v1/notifications/123/dismiss")]
    [TestCase("api/v1/notifications/123/")]
    [TestCase("api/v1/notifications/")]
    [TestCase("api/v1/notifications//")]
    [TestCase("api/v1/notifications/123/456")]
    [TestCase("api/v1/accounts/verify_credentials/")]
    public void A_path_with_an_extra_segment_or_a_trailing_slash_is_refused(string path) =>
        Create(_ => true).IsAllowed(HttpMethod.Get, path).ShouldBeFalse();

    [Test]
    public void The_refusal_message_names_no_path()
    {
        const string Marker = "secret-path-marker";

        var exception = Should.Throw<ReadOnlyRequestRefusedException>(() => Create().EnsureAllowed(HttpMethod.Post, Marker));

        exception.Message.ShouldNotContain(Marker);
        exception.Message.ShouldNotBeNullOrWhiteSpace();
    }

    [Test]
    public void A_path_is_matched_exactly_not_by_case_folding() =>
        Create().IsAllowed(HttpMethod.Get, "API/V1/notifications").ShouldBeFalse();

    [TestCase("v0/item/8863.json", true)]
    [TestCase("v0/item/8863", false)]
    [TestCase("v0/item/8863.json.json", false)]
    [TestCase("v0/item/.json", false)]
    [TestCase("v0/item/abc.json", false)]
    [TestCase("v0/item/8863.JSON", false)]
    public void A_placeholder_with_a_literal_suffix_matches_only_with_that_suffix(string path, bool allowed) =>
        CreateRoutes().IsAllowed(HttpMethod.Get, path).ShouldBe(allowed);

    [Test]
    public void Each_placeholder_uses_its_own_predicate()
    {
        var list = CreateRoutes();

        list.IsAllowed(HttpMethod.Get, "v0/user/pg.json").ShouldBeTrue();
        list.IsAllowed(HttpMethod.Get, "v0/item/pg.json").ShouldBeFalse();
        list.IsAllowed(HttpMethod.Get, "v0/user/8863.json").ShouldBeTrue();
        list.IsAllowed(HttpMethod.Get, "v0/user/p.g.json").ShouldBeFalse();
    }

    [Test]
    public void A_route_with_another_method_than_get_is_refused_at_construction() =>
        Should.Throw<ArgumentException>(() => new ReadOnlyHttpAllowList(
            [new AllowedRoute(HttpMethod.Get, UserTemplate), new AllowedRoute(HttpMethod.Post, ItemTemplate)], Placeholders(), AnyHost));

    [TestCase("v0/item/{x}.json")]
    [TestCase("v0/{item}/{x}")]
    [TestCase("v0/item/{item}{user}")]
    public void An_unknown_placeholder_in_a_template_is_refused_at_construction(string template) =>
        Should.Throw<ArgumentException>(() => new ReadOnlyHttpAllowList([new AllowedRoute(HttpMethod.Get, template)], Placeholders(), AnyHost));

    [Test]
    public void The_host_predicate_is_applied()
    {
        var pinned = new ReadOnlyHttpAllowList(
            [new AllowedRoute(HttpMethod.Get, ItemTemplate)], Placeholders(), host => host == PinnedHost);
        var open = new ReadOnlyHttpAllowList([new AllowedRoute(HttpMethod.Get, ItemTemplate)], Placeholders(), AnyHost);

        pinned.IsAllowedHost(PinnedHost).ShouldBeTrue();
        pinned.IsAllowedHost("other.example").ShouldBeFalse();
        open.IsAllowedHost("other.example").ShouldBeTrue();
    }

    [TestCase("api/v1/notifications/12%2F34")]
    [TestCase("api/v1/notifications/%2E%2E")]
    [TestCase("api/v1/notifications/12%00")]
    [TestCase("v0/item/88%2F63.json")]
    public void A_segment_with_a_percent_sign_is_refused_even_by_an_accept_all_predicate(string path)
    {
        Create(_ => true).IsAllowed(HttpMethod.Get, path).ShouldBeFalse();
        AcceptAllRoutes().IsAllowed(HttpMethod.Get, path).ShouldBeFalse();
    }

    [TestCase("api/v1/notifications/..")]
    [TestCase("api/v1/notifications/.")]
    [TestCase("api/v1/../notifications")]
    [TestCase("./api/v1/notifications")]
    public void A_dot_or_dot_dot_segment_is_refused(string path)
    {
        Create(_ => true).IsAllowed(HttpMethod.Get, path).ShouldBeFalse();
        AcceptAllRoutes().IsAllowed(HttpMethod.Get, path).ShouldBeFalse();
    }

    [TestCase("api/v1/notifications/12\\34")]
    [TestCase("api/v1/notifications/\\")]
    public void A_segment_with_a_backslash_is_refused(string path) =>
        Create(_ => true).IsAllowed(HttpMethod.Get, path).ShouldBeFalse();

    [Test]
    public void A_whole_segment_placeholder_means_get_and_takes_no_suffix()
    {
        var list = Create();

        list.IsAllowed(HttpMethod.Get, OnePath).ShouldBeTrue();
        list.IsAllowed(HttpMethod.Get, "api/v1/notifications/123.json").ShouldBeFalse();
        list.IsAllowed(HttpMethod.Post, OnePath).ShouldBeFalse();
        Create(_ => true).IsAllowed(HttpMethod.Get, "api/v1/notifications/anything.json").ShouldBeTrue();
        Create(_ => true).IsAllowed(HttpMethod.Get, "api/v1/notifications/").ShouldBeFalse();
    }

    [Test]
    public void Route_of_returns_the_matching_route_with_its_rule()
    {
        var rule = new QueryRule(
            new Dictionary<string, Func<string, bool>>(StringComparer.Ordinal) { ["limit"] = value => value == "60" },
            new HashSet<string>(StringComparer.Ordinal) { "limit" });
        var ruled = new AllowedRoute(HttpMethod.Get, "notifications.json", rule);
        var plain = new AllowedRoute(HttpMethod.Get, ItemTemplate);
        var list = new ReadOnlyHttpAllowList([ruled, plain], Placeholders(), AnyHost);

        list.RouteOf(HttpMethod.Get, "/notifications.json").ShouldBeSameAs(ruled);
        list.RouteOf(HttpMethod.Get, "notifications.json")!.Query.ShouldBeSameAs(rule);
        list.RouteOf(HttpMethod.Get, "v0/item/12.json").ShouldBeSameAs(plain);
        list.RouteOf(HttpMethod.Get, "v0/item/12.json")!.Query.ShouldBeNull();
        list.RouteOf(HttpMethod.Get, "posts.json").ShouldBeNull();
        list.RouteOf(HttpMethod.Post, "notifications.json").ShouldBeNull();
        list.IsAllowed(HttpMethod.Get, "notifications.json").ShouldBeTrue();
    }

    [Test]
    public void A_rule_whose_required_keys_are_not_allowed_is_refused_at_construction()
    {
        var rule = new QueryRule(
            new Dictionary<string, Func<string, bool>>(StringComparer.Ordinal) { ["limit"] = _ => true },
            new HashSet<string>(StringComparer.Ordinal) { "limit", "silent" });

        Should.Throw<ArgumentException>(() =>
            new ReadOnlyHttpAllowList([new AllowedRoute(HttpMethod.Get, "notifications.json", rule)], Placeholders(), AnyHost));
    }

    [Test]
    public void A_post_route_with_a_body_rule_and_a_body_limit_is_allowed_for_post_only()
    {
        var route = new AllowedRoute(HttpMethod.Post, PostTemplate, Body: SampleBody());
        var list = new ReadOnlyHttpAllowList([route], Placeholders(), AnyHost, BodyLimit);

        list.IsAllowed(HttpMethod.Post, PostTemplate).ShouldBeTrue();
        list.RouteOf(HttpMethod.Post, "/" + PostTemplate).ShouldBeSameAs(route);
        list.IsAllowed(HttpMethod.Get, PostTemplate).ShouldBeFalse();
        list.IsAllowed(HttpMethod.Put, PostTemplate).ShouldBeFalse();
        list.MaxBodyBytes.ShouldBe(BodyLimit);
    }

    [Test]
    public void A_post_route_without_a_body_rule_is_refused_at_construction()
    {
        Should.NotThrow(() => new ReadOnlyHttpAllowList(
            [new AllowedRoute(HttpMethod.Post, PostTemplate, Body: SampleBody())], Placeholders(), AnyHost, BodyLimit));
        Should.Throw<ArgumentException>(() => new ReadOnlyHttpAllowList(
            [new AllowedRoute(HttpMethod.Post, PostTemplate)], Placeholders(), AnyHost, BodyLimit));
    }

    [Test]
    public void A_get_route_with_a_body_rule_is_refused_at_construction()
    {
        Should.Throw<ArgumentException>(() => new ReadOnlyHttpAllowList(
            [new AllowedRoute(HttpMethod.Get, PostTemplate, Body: SampleBody())], Placeholders(), AnyHost, BodyLimit));
        Should.Throw<ArgumentException>(() => new ReadOnlyHttpAllowList(
            [new AllowedRoute(HttpMethod.Get, PostTemplate, Body: RequestBodyRule.Empty)], Placeholders(), AnyHost, BodyLimit));
    }

    [TestCase("PUT")]
    [TestCase("DELETE")]
    [TestCase("PATCH")]
    [TestCase("HEAD")]
    [TestCase("OPTIONS")]
    public void Put_delete_patch_and_head_routes_are_refused_at_construction(string method)
    {
        Should.Throw<ArgumentException>(() => new ReadOnlyHttpAllowList(
            [new AllowedRoute(new HttpMethod(method), PostTemplate, Body: SampleBody())], Placeholders(), AnyHost, BodyLimit));
        Should.Throw<ArgumentException>(() => new ReadOnlyHttpAllowList(
            [new AllowedRoute(new HttpMethod(method), PostTemplate)], Placeholders(), AnyHost, BodyLimit));
    }

    [TestCase(0)]
    [TestCase(-1)]
    [TestCase(RequestBodyRule.MaxAllowedBodyBytes + 1)]
    public void A_post_route_without_a_body_limit_is_refused(int maxBodyBytes)
    {
        Should.NotThrow(() => new ReadOnlyHttpAllowList(
            [new AllowedRoute(HttpMethod.Post, PostTemplate, Body: SampleBody())], Placeholders(), AnyHost, RequestBodyRule.MaxAllowedBodyBytes));
        Should.Throw<ArgumentException>(() => new ReadOnlyHttpAllowList(
            [new AllowedRoute(HttpMethod.Post, PostTemplate, Body: SampleBody())], Placeholders(), AnyHost, maxBodyBytes));
    }

    [Test]
    public void A_post_route_without_a_limit_argument_is_refused() =>
        Should.Throw<ArgumentException>(() => new ReadOnlyHttpAllowList(
            [new AllowedRoute(HttpMethod.Post, PostTemplate, Body: SampleBody())], Placeholders(), AnyHost));

    [Test]
    public void A_post_route_with_a_query_rule_is_refused()
    {
        var query = new QueryRule(
            new Dictionary<string, Func<string, bool>>(StringComparer.Ordinal) { ["limit"] = _ => true },
            new HashSet<string>(StringComparer.Ordinal));

        Should.Throw<ArgumentException>(() => new ReadOnlyHttpAllowList(
            [new AllowedRoute(HttpMethod.Post, PostTemplate, query, SampleBody())], Placeholders(), AnyHost, BodyLimit));
    }

    [Test]
    public void Required_body_keys_must_be_allowed_keys()
    {
        var rule = new RequestBodyRule(
            new Dictionary<string, Func<JsonElement, bool>>(StringComparer.Ordinal) { ["limit"] = _ => true },
            new HashSet<string>(StringComparer.Ordinal) { "limit", "markAsRead" });

        Should.Throw<ArgumentException>(() => new ReadOnlyHttpAllowList(
            [new AllowedRoute(HttpMethod.Post, PostTemplate, Body: rule)], Placeholders(), AnyHost, BodyLimit));
    }

    [Test]
    public void Existing_lists_still_refuse_post()
    {
        string[] mastodon = ["api/v1/notifications", "api/v1/notifications/77", "api/v1/apps/verify_credentials"];
        string[] hackerNews = ["v0/user/pg.json", "v0/item/8863.json"];
        string[] discourse = ["session/current.json", "notifications.json", "posts/12.json"];

        foreach (var path in mastodon)
        {
            MastodonApiPaths.AllowList.IsAllowed(HttpMethod.Get, path).ShouldBeTrue(path);
            MastodonApiPaths.AllowList.IsAllowed(HttpMethod.Post, path).ShouldBeFalse(path);
        }

        foreach (var path in hackerNews)
        {
            HackerNewsApiPaths.AllowList.IsAllowed(HttpMethod.Get, path).ShouldBeTrue(path);
            HackerNewsApiPaths.AllowList.IsAllowed(HttpMethod.Post, path).ShouldBeFalse(path);
        }

        foreach (var path in discourse)
        {
            DiscourseApiPaths.AllowList.IsAllowed(HttpMethod.Get, path).ShouldBeTrue(path);
            DiscourseApiPaths.AllowList.IsAllowed(HttpMethod.Post, path).ShouldBeFalse(path);
        }

        MastodonApiPaths.AllowList.MaxBodyBytes.ShouldBe(0);
        HackerNewsApiPaths.AllowList.MaxBodyBytes.ShouldBe(0);
        DiscourseApiPaths.AllowList.MaxBodyBytes.ShouldBe(0);
    }

    private static RequestBodyRule SampleBody() =>
        new(
            new Dictionary<string, Func<JsonElement, bool>>(StringComparer.Ordinal) { ["markAsRead"] = JsonValueRules.IsFalse },
            new HashSet<string>(StringComparer.Ordinal) { "markAsRead" });

    private static ReadOnlyHttpAllowList AcceptAllRoutes() =>
        new(
            [new AllowedRoute(HttpMethod.Get, ItemTemplate), new AllowedRoute(HttpMethod.Get, "v0/{item}/{user}")],
            new Dictionary<string, Func<string, bool>>(StringComparer.Ordinal) { ["{item}"] = _ => true, ["{user}"] = _ => true },
            AnyHost);

    private static Dictionary<string, Func<string, bool>> Placeholders() =>
        new(StringComparer.Ordinal)
        {
            ["{user}"] = segment => segment.Length > 0 && segment.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_'),
            ["{item}"] = segment => segment.Length > 0 && segment.All(char.IsAsciiDigit),
        };

    private static ReadOnlyHttpAllowList CreateRoutes() =>
        new([new AllowedRoute(HttpMethod.Get, UserTemplate), new AllowedRoute(HttpMethod.Get, ItemTemplate)], Placeholders(), AnyHost);
}
