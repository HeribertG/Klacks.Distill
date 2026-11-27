// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Klacks.Distill.Api.Infrastructure.Slack;
using Klacks.Distill.Tests.Integration;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

[TestFixture]
public class SlackManifestApiTests
{
    private const string ManifestPath = "/api/slack/app-manifest";

    [Test]
    public async Task The_manifest_is_served_as_utf8_text_to_the_signed_in_owner()
    {
        await TestDatabase.ResetAsync();
        using var factory = new DistillApiFactory();
        using var client = await factory.CreateSignedInClientAsync();

        var response = await client.GetAsync(ManifestPath);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("text/plain");
        response.Content.Headers.ContentType.CharSet.ShouldBe("utf-8");
        (await response.Content.ReadAsStringAsync()).ShouldBe(new EmbeddedSlackAppManifestSource().Read());
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
    }

    [Test]
    public async Task Without_a_session_the_manifest_is_refused()
    {
        using var factory = new DistillApiFactory();
        using var client = factory.CreateGuardedClient();

        (await client.GetAsync(ManifestPath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
