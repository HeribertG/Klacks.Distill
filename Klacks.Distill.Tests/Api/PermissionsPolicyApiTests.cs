// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Klacks.Distill.Tests.Integration;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The permissions policy on the real application: an anonymous API route, a route that answers 401, a refusal of the request guard and
/// a signed-in API route all carry it, so the page may use the microphone (own origin only) and never the camera or the location.
/// </summary>
[TestFixture]
public class PermissionsPolicyApiTests
{
    private const string PermissionsPolicyHeader = "Permissions-Policy";
    private const string ExpectedPermissionsPolicy = "microphone=(self), camera=(), geolocation=()";

    private DistillApiFactory _factory = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _factory = new DistillApiFactory();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown() => _factory.Dispose();

    [TestCase("/api/session", HttpStatusCode.OK)]
    [TestCase("/api/notes", HttpStatusCode.Unauthorized)]
    public async Task An_anonymous_answer_carries_the_policy(string path, HttpStatusCode expectedStatus)
    {
        using var client = _factory.CreateGuardedClient();

        var response = await client.GetAsync(path);

        response.StatusCode.ShouldBe(expectedStatus);
        response.Headers.GetValues(PermissionsPolicyHeader).Single().ShouldBe(ExpectedPermissionsPolicy);
    }

    [Test]
    public async Task A_refusal_of_the_request_guard_carries_the_policy()
    {
        using var client = _factory.CreateClient();

        var response = await client.PostAsync("/api/session/login", content: null);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        response.Headers.GetValues(PermissionsPolicyHeader).Single().ShouldBe(ExpectedPermissionsPolicy);
    }

    [Test]
    public async Task A_signed_in_answer_carries_the_policy()
    {
        using var client = await _factory.CreateSignedInClientAsync();

        var response = await client.GetAsync("/api/settings");

        response.Headers.GetValues(PermissionsPolicyHeader).Single().ShouldBe(ExpectedPermissionsPolicy);
    }

    [TearDown]
    public Task TearDown() => TestDatabase.RemoveOwnerAsync();
}
