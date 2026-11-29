// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Tests.Application;
using Klacks.Distill.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// <c>GET /api/session</c> tells a signed-in owner whether a profile picture is stored and its version (the stored time in Unix
/// milliseconds); an answer without a signed-in session never names either, also when a picture is stored.
/// </summary>
[TestFixture]
public class SessionProfilePictureApiTests
{
    private const string SessionPath = "/api/session";
    private const string PicturePath = "/api/profile/picture";
    private const string HasPictureProperty = "hasProfilePicture";
    private const string VersionProperty = "profilePictureVersion";
    private const int StepMilliseconds = 1_500;

    private static readonly DateTimeOffset Start = new DateTimeOffset(2026, 11, 29, 10, 0, 0, TimeSpan.Zero).AddTicks(4_567_890);

    private AdjustableTimeProvider _time = null!;
    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _time = new AdjustableTimeProvider(Start);
        _factory = new DistillApiFactory(services => services.AddSingleton<TimeProvider>(_time));
        _client = await _factory.CreateSignedInClientAsync();
    }

    [TearDown]
    public void TearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Test]
    public async Task Without_a_picture_the_signed_in_answer_has_none_and_no_version()
    {
        var state = await StateAsync(_client);

        state.GetProperty(HasPictureProperty).GetBoolean().ShouldBeFalse();
        state.GetProperty(VersionProperty).ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task After_an_upload_the_version_is_the_stored_time_in_unix_milliseconds_and_a_replace_moves_it()
    {
        await PutAsync();
        var first = await StateAsync(_client);
        _time.Advance(TimeSpan.FromMilliseconds(StepMilliseconds));
        await PutAsync();
        var second = await StateAsync(_client);

        first.GetProperty(HasPictureProperty).GetBoolean().ShouldBeTrue();
        first.GetProperty(VersionProperty).GetInt64().ShouldBe(Start.ToUnixTimeMilliseconds());
        second.GetProperty(VersionProperty).GetInt64().ShouldBe(await StoredVersionAsync());
        (second.GetProperty(VersionProperty).GetInt64() - first.GetProperty(VersionProperty).GetInt64()).ShouldBe(StepMilliseconds);
    }

    [Test]
    public async Task After_a_delete_the_answer_has_no_picture_and_no_version()
    {
        await PutAsync();

        (await _client.DeleteAsync(PicturePath)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var state = await StateAsync(_client);

        state.GetProperty(HasPictureProperty).GetBoolean().ShouldBeFalse();
        state.GetProperty(VersionProperty).ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task An_answer_without_a_session_never_names_a_stored_picture()
    {
        await PutAsync();
        using var anonymous = _factory.CreateGuardedClient();

        var state = await StateAsync(anonymous);

        state.GetProperty("state").GetString().ShouldBe("SignedOut");
        state.GetProperty(HasPictureProperty).GetBoolean().ShouldBeFalse();
        state.GetProperty(VersionProperty).ValueKind.ShouldBe(JsonValueKind.Null);
    }

    private async Task PutAsync()
    {
        var content = new ByteArrayContent(ProfilePictureContentTests.Jpeg(ProfilePictureRules.MinBytes));
        content.Headers.ContentType = new MediaTypeHeaderValue(ProfilePictureRules.MediaType);
        (await _client.PutAsync(PicturePath, content)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private static async Task<JsonElement> StateAsync(HttpClient client) =>
        JsonDocument.Parse(await client.GetStringAsync(SessionPath)).RootElement.Clone();

    private static async Task<long> StoredVersionAsync()
    {
        await using var context = TestDatabase.CreateContext();
        var stored = await context.ProfilePictures.AsNoTracking().SingleAsync();
        return new DateTimeOffset(stored.UpdatedUtc).ToUnixTimeMilliseconds();
    }
}
