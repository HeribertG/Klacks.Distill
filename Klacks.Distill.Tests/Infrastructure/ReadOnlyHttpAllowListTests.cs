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
}
