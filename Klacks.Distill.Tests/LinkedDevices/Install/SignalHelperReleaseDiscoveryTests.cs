// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text;
using Klacks.Distill.Api.Infrastructure.LinkedDevices.Install;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace Klacks.Distill.Tests.LinkedDevices.Install;

[TestFixture]
public sealed class SignalHelperReleaseDiscoveryTests
{
    private const string List = """
        [
          {"tag_name":"v1.0.0","draft":false,"prerelease":false,"assets":[{"name":"manifest.json"},{"name":"manifest.json.sig"}]},
          {"tag_name":"distill-sm-v2027.02.1","draft":true,"prerelease":false,"assets":[{"name":"manifest.json"},{"name":"manifest.json.sig"}]},
          {"tag_name":"distill-sm-v2027.03.1","draft":false,"prerelease":true,"assets":[{"name":"manifest.json"},{"name":"manifest.json.sig"}]},
          {"tag_name":"distill-sm-v2027.04.1","draft":false,"prerelease":false,"assets":[{"name":"SHA256SUMS"}]},
          {"tag_name":"distill-sm-v2026.12.10","draft":false,"prerelease":false,"assets":[{"name":"manifest.json"},{"name":"manifest.json.sig"}]},
          {"tag_name":"distill-sm-v2026.12.9","draft":false,"prerelease":false,"assets":[{"name":"manifest.json"},{"name":"manifest.json.sig"}]}
        ]
        """;

    [Test]
    public void The_highest_published_signed_tag_wins_and_drafts_prereleases_unsigned_and_foreign_tags_are_skipped()
    {
        SignalHelperReleaseDiscovery.NewestSignedTag(Encoding.UTF8.GetBytes(List)).ShouldBe("distill-sm-v2026.12.10");
    }

    [TestCase("[]")]
    [TestCase("{\"message\":\"API rate limit exceeded\"}")]
    [TestCase("not json")]
    public void A_list_without_a_signed_release_names_none(string answer)
    {
        SignalHelperReleaseDiscovery.NewestSignedTag(Encoding.UTF8.GetBytes(answer)).ShouldBeNull();
    }

    [Test]
    public async Task A_rate_limit_keeps_the_last_known_tag_and_the_list_is_read_again_only_when_due()
    {
        using var handler = new FakeReleaseHttpHandler();
        var clock = new ManualTimeProvider(DateTimeOffset.UtcNow);
        var discovery = new SignalHelperReleaseDiscovery(
            new SignalHelperDownloader(handler.Factory()), clock, NullLogger<SignalHelperReleaseDiscovery>.Instance);
        FakeSignalRelease.ServeReleaseList(handler, FakeSignalRelease.NewerTag);
        await discovery.RefreshIfDueAsync(CancellationToken.None);
        discovery.NewestTag.ShouldBe(FakeSignalRelease.NewerTag);

        handler.Answers[FakeSignalRelease.ReleaseList] = () => new HttpResponseMessage(HttpStatusCode.Forbidden);
        clock.Advance(TimeSpan.FromHours(23));
        await discovery.RefreshIfDueAsync(CancellationToken.None);
        handler.Asked.Count.ShouldBe(1);

        clock.Advance(TimeSpan.FromHours(2));
        await discovery.RefreshIfDueAsync(CancellationToken.None);
        handler.Asked.Count.ShouldBe(2);
        discovery.NewestTag.ShouldBe(FakeSignalRelease.NewerTag);

        clock.Advance(TimeSpan.FromMinutes(30));
        await discovery.RefreshIfDueAsync(CancellationToken.None);
        handler.Asked.Count.ShouldBe(2);
        clock.Advance(TimeSpan.FromMinutes(31));
        await discovery.RefreshIfDueAsync(CancellationToken.None);
        handler.Asked.Count.ShouldBe(3);
    }

    [Test]
    public async Task A_read_cut_off_by_the_caller_is_not_tried_again_before_the_retry_time()
    {
        using var handler = new FakeReleaseHttpHandler();
        var clock = new ManualTimeProvider(DateTimeOffset.UtcNow);
        var discovery = new SignalHelperReleaseDiscovery(
            new SignalHelperDownloader(handler.Factory()), clock, NullLogger<SignalHelperReleaseDiscovery>.Instance);
        using var cancelled = new CancellationTokenSource();
        handler.Answers[FakeSignalRelease.ReleaseList] = () =>
        {
            cancelled.Cancel();
            throw new TaskCanceledException();
        };

        await Should.ThrowAsync<OperationCanceledException>(() => discovery.RefreshIfDueAsync(cancelled.Token));
        await discovery.RefreshIfDueAsync(CancellationToken.None);

        handler.Asked.Count.ShouldBe(1);
    }

    [TestCase("distill-sm-v2026.12.10", "distill-sm-v2026.12.9", 1)]
    [TestCase("distill-sm-v2027.01.1", "distill-sm-v2026.12.99", 1)]
    [TestCase("distill-sm-v2026.12.2", "distill-sm-v2026.12.2", 0)]
    public void Tags_are_ordered_by_year_month_and_number(string left, string right, int sign)
    {
        Math.Sign(SignalHelperVersion.FromTag(left)!.CompareTo(SignalHelperVersion.FromTag(right))).ShouldBe(sign);
    }

    [TestCase("distill-sm-v2026.12")]
    [TestCase("distill-sm-v2026.12.2-rc")]
    [TestCase("../distill-sm-v2026.12.2")]
    [TestCase(null)]
    public void Other_tags_have_no_version(string? tag)
    {
        SignalHelperVersion.FromTag(tag).ShouldBeNull();
    }
}
