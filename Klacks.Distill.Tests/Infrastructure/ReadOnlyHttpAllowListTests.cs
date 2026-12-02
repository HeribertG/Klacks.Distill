// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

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

    private static ReadOnlyHttpAllowList Create(Func<string, bool>? isIdSegment = null) =>
        new([ListPath, MeTemplate, OneTemplate], isIdSegment ?? (segment => segment.All(char.IsAsciiDigit)));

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
            [new AllowedRoute(HttpMethod.Get, UserTemplate), new AllowedRoute(HttpMethod.Post, ItemTemplate)], Placeholders(), null));

    [TestCase("v0/item/{x}.json")]
    [TestCase("v0/{item}/{x}")]
    [TestCase("v0/item/{item}{user}")]
    public void An_unknown_placeholder_in_a_template_is_refused_at_construction(string template) =>
        Should.Throw<ArgumentException>(() => new ReadOnlyHttpAllowList([new AllowedRoute(HttpMethod.Get, template)], Placeholders(), null));

    [Test]
    public void The_host_predicate_is_applied_and_null_allows_any_host()
    {
        var pinned = new ReadOnlyHttpAllowList(
            [new AllowedRoute(HttpMethod.Get, ItemTemplate)], Placeholders(), host => host == PinnedHost);
        var open = new ReadOnlyHttpAllowList([new AllowedRoute(HttpMethod.Get, ItemTemplate)], Placeholders(), null);

        pinned.IsAllowedHost(PinnedHost).ShouldBeTrue();
        pinned.IsAllowedHost("other.example").ShouldBeFalse();
        open.IsAllowedHost("other.example").ShouldBeTrue();
        Create().IsAllowedHost("any.example").ShouldBeTrue();
    }

    [Test]
    public void The_old_constructor_still_means_get_and_whole_segment_ids()
    {
        var list = Create();

        list.IsAllowed(HttpMethod.Get, OnePath).ShouldBeTrue();
        list.IsAllowed(HttpMethod.Get, "api/v1/notifications/123.json").ShouldBeFalse();
        list.IsAllowed(HttpMethod.Post, OnePath).ShouldBeFalse();
        Create(_ => true).IsAllowed(HttpMethod.Get, "api/v1/notifications/anything.json").ShouldBeTrue();
        Create(_ => true).IsAllowed(HttpMethod.Get, "api/v1/notifications/").ShouldBeFalse();
    }

    private static Dictionary<string, Func<string, bool>> Placeholders() =>
        new(StringComparer.Ordinal)
        {
            ["{user}"] = segment => segment.Length > 0 && segment.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_'),
            ["{item}"] = segment => segment.Length > 0 && segment.All(char.IsAsciiDigit),
        };

    private static ReadOnlyHttpAllowList CreateRoutes() =>
        new([new AllowedRoute(HttpMethod.Get, UserTemplate), new AllowedRoute(HttpMethod.Get, ItemTemplate)], Placeholders(), null);
}
