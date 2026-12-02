// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Discourse;
using Klacks.Distill.Api.Infrastructure.Network;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The identity check of a Discourse key over the read client: found, refused key, rate limit with seconds, anything else unavailable.
/// </summary>
[TestFixture]
public class DiscourseIdentityLookupTests
{
    private const string Host = "forum.example";
    private const string Key = "0123456789abcdef0123456789abcdef";
    private const string MePath = "session/current.json";

    private FakeDiscourseHttpHandler _forum = null!;

    [SetUp]
    public void SetUp() => _forum = new FakeDiscourseHttpHandler();

    [TearDown]
    public void TearDown() => _forum.Dispose();

    [Test]
    public async Task A_readable_user_is_found()
    {
        _forum.OnJson(MePath, DiscourseTestJson.Me(7, "owner"));

        var check = await Lookup().CheckAsync(Guid.Empty, Host, Key, CancellationToken.None);

        check.Kind.ShouldBe(DiscourseIdentityCheckKind.Found);
        check.Identity!.UserId.ShouldBe("7");
        check.Identity.UserName.ShouldBe("owner");
        check.ToString().ShouldNotContain("owner");
    }

    [Test]
    public async Task A_refused_key_a_rate_limit_and_a_failure_are_told_apart()
    {
        _forum.Enqueue(MePath, new FakeHttpAnswer(HttpStatusCode.Forbidden, DiscourseTestJson.Forbidden("invalid_access")));
        _forum.Enqueue(MePath, FakeHttpAnswer.WithStatus(HttpStatusCode.TooManyRequests, new Dictionary<string, string> { ["Retry-After"] = "9" }));
        _forum.Enqueue(MePath, new FakeHttpAnswer(HttpStatusCode.Forbidden, DiscourseTestJson.Forbidden("not_logged_in")));
        _forum.Enqueue(MePath, FakeHttpAnswer.WithStatus(HttpStatusCode.BadGateway));
        var lookup = Lookup();

        (await lookup.CheckAsync(Guid.Empty, Host, Key, CancellationToken.None)).Kind.ShouldBe(DiscourseIdentityCheckKind.KeyRefused);
        var limited = await lookup.CheckAsync(Guid.Empty, Host, Key, CancellationToken.None);
        limited.Kind.ShouldBe(DiscourseIdentityCheckKind.RateLimited);
        limited.RetryAfterSeconds.ShouldBe(9);
        (await lookup.CheckAsync(Guid.Empty, Host, Key, CancellationToken.None)).Kind.ShouldBe(DiscourseIdentityCheckKind.Unavailable);
        (await lookup.CheckAsync(Guid.Empty, Host, Key, CancellationToken.None)).Kind.ShouldBe(DiscourseIdentityCheckKind.Unavailable);
        (await lookup.CheckAsync(Guid.Empty, Host, "bad", CancellationToken.None)).Kind.ShouldBe(DiscourseIdentityCheckKind.KeyRefused);
    }

    private DiscourseIdentityLookup Lookup()
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ =>
        {
            var guard = new ReadOnlyRequestGuardHandler(DiscourseApiPaths.AllowList, DiscourseApiPaths.NoQueryKeys) { InnerHandler = _forum };
            var http = new HttpClient(guard, disposeHandler: false);
            NetworkHttpClientSetup.ApplyDefaultHeaders(http, DiscourseApiConstants.ClientOptions);
            return http;
        });
        return new DiscourseIdentityLookup(
            new DiscourseApiClient(factory, DiscourseApiConstants.ClientOptions, new CapturingLogger<DiscourseApiClient>(new LogCapture())));
    }
}
