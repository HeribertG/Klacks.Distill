// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Tests.Application;
using Klacks.Distill.Tests.Integration;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;
using HeaderNames = Microsoft.Net.Http.Headers.HeaderNames;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The profile picture routes on the real server (which enforces the body limit): a stored JPEG comes back byte for byte with its
/// headers, a replace and a delete take effect, a wrong content type is 415, bytes that are no JPEG are 400, a body over the limit is
/// 413 by its Content-Length and chunked, the routes need the session (and a write the guard header), and the bytes never reach the log.
/// </summary>
[TestFixture]
public class ProfilePictureApiTests
{
    private const string PicturePath = "/api/profile/picture";
    private const string PngMediaType = "image/png";
    private const string TextMediaType = "text/plain";
    private const string OctetMediaType = "application/octet-stream";
    private const string PictureCacheControl = "private, no-store";
    private const string InlineDisposition = "inline";
    private const string Marker = "profile-picture-marker-4c1d";

    private static readonly string[] TraceCategories = ["Microsoft", "Microsoft.AspNetCore", "Microsoft.EntityFrameworkCore", "Klacks"];

    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _factory = DistillApiFactory.StartOnKestrel(services => services.AddLogging(logging =>
        {
            logging.SetMinimumLevel(LogLevel.Trace);
            foreach (var category in TraceCategories)
            {
                logging.AddFilter(category, LogLevel.Trace);
            }
        }));
        _client = await _factory.CreateSignedInClientAsync();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _factory.Logs.Clear();
    }

    [Test]
    public async Task Without_a_stored_picture_the_answer_is_404()
    {
        (await _client.GetAsync(PicturePath)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task A_stored_picture_comes_back_byte_for_byte_with_its_headers()
    {
        var picture = MarkedJpeg(ProfilePictureRules.MinBytes * 4);

        (await PutAsync(picture)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var response = await _client.GetAsync(PicturePath);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsByteArrayAsync()).ShouldBe(picture);
        response.Content.Headers.ContentType!.MediaType.ShouldBe(ProfilePictureRules.MediaType);
        response.Headers.NonValidated[HeaderNames.CacheControl].ToString().ShouldBe(PictureCacheControl);
        response.Headers.GetValues(HeaderNames.XContentTypeOptions).Single().ShouldBe(SecurityHeaderValues.ContentTypeOptions);
        response.Content.Headers.ContentDisposition!.DispositionType.ShouldBe(InlineDisposition);
        response.Content.Headers.ContentDisposition.FileName.ShouldBeNull();
    }

    [Test]
    public async Task A_second_upload_replaces_the_first()
    {
        await PutAsync(MarkedJpeg(ProfilePictureRules.MinBytes * 2));
        var second = ProfilePictureContentTests.Jpeg(ProfilePictureRules.MinBytes * 3);

        (await PutAsync(second)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await _client.GetByteArrayAsync(PicturePath)).ShouldBe(second);
    }

    [Test]
    public async Task The_smallest_and_the_largest_picture_are_accepted()
    {
        (await PutAsync(ProfilePictureContentTests.Jpeg(ProfilePictureRules.MinBytes))).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var largest = ProfilePictureContentTests.Jpeg(ProfilePictureRules.MaxBytes);

        (await PutAsync(largest)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await _client.GetByteArrayAsync(PicturePath)).ShouldBe(largest);
    }

    [Test]
    public async Task A_delete_removes_the_picture_and_answers_204_also_when_none_is_stored()
    {
        await PutAsync(MarkedJpeg(ProfilePictureRules.MinBytes * 2));

        (await _client.DeleteAsync(PicturePath)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _client.GetAsync(PicturePath)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await _client.DeleteAsync(PicturePath)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [TestCase(PngMediaType)]
    [TestCase(TextMediaType)]
    [TestCase(OctetMediaType)]
    public async Task Another_content_type_is_415_and_stores_nothing(string mediaType)
    {
        var content = new ByteArrayContent(MarkedJpeg(ProfilePictureRules.MinBytes * 2));
        content.Headers.ContentType = new MediaTypeHeaderValue(mediaType);

        (await _client.PutAsync(PicturePath, content)).StatusCode.ShouldBe(HttpStatusCode.UnsupportedMediaType);

        (await _client.GetAsync(PicturePath)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task A_body_without_a_content_type_is_415()
    {
        var content = new ByteArrayContent(MarkedJpeg(ProfilePictureRules.MinBytes * 2));

        (await _client.PutAsync(PicturePath, content)).StatusCode.ShouldBe(HttpStatusCode.UnsupportedMediaType);
    }

    private static IEnumerable<TestCaseData> NotJpegBodies()
    {
        var png = new byte[ProfilePictureRules.MinBytes * 2];
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(png, 0);
        yield return new TestCaseData(png).SetName("{m}(png)");
        var gif = new byte[ProfilePictureRules.MinBytes * 2];
        Encoding.ASCII.GetBytes("GIF89a").CopyTo(gif, 0);
        yield return new TestCaseData(gif).SetName("{m}(gif)");
        yield return new TestCaseData(Encoding.UTF8.GetBytes(Marker + new string('x', ProfilePictureRules.MinBytes))).SetName("{m}(text)");
        yield return new TestCaseData(ProfilePictureContentTests.Jpeg(ProfilePictureRules.MinBytes - 1)).SetName("{m}(too short)");
        var noEnd = MarkedJpeg(ProfilePictureRules.MinBytes * 2);
        noEnd[^1] = 0x00;
        yield return new TestCaseData(noEnd).SetName("{m}(no end marker)");
        yield return new TestCaseData(Array.Empty<byte>()).SetName("{m}(empty)");
    }

    [TestCaseSource(nameof(NotJpegBodies))]
    public async Task Bytes_that_are_no_jpeg_are_400_store_nothing_and_are_never_echoed(byte[] body)
    {
        var response = await PutAsync(body);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).ShouldNotContain(Marker);
        (await _client.GetAsync(PicturePath)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        AssertNotLogged(body);
    }

    [Test]
    public async Task A_body_over_the_limit_by_its_content_length_is_413_and_stores_nothing()
    {
        var body = MarkedJpeg(ProfilePictureRules.MaxBytes + 1);

        var response = await PutAsync(body);

        response.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
        (await response.Content.ReadAsStringAsync()).ShouldNotContain(Marker);
        (await _client.GetAsync(PicturePath)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        _factory.Logs.ErrorCount.ShouldBe(0);
        AssertNotLogged(body);
    }

    [Test]
    public async Task A_chunked_body_over_the_limit_is_413_and_stores_nothing()
    {
        var body = MarkedJpeg(ProfilePictureRules.MaxBytes + 1);
        var content = new ChunkedByteContent(body);
        content.Headers.ContentType = new MediaTypeHeaderValue(ProfilePictureRules.MediaType);
        using var request = new HttpRequestMessage(HttpMethod.Put, PicturePath) { Content = content };
        request.Headers.TransferEncodingChunked = true;

        var response = await _client.SendAsync(request);

        request.Content.Headers.ContentLength.ShouldBeNull();
        response.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
        (await _client.GetAsync(PicturePath)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        _factory.Logs.ErrorCount.ShouldBe(0);
        AssertNotLogged(body);
    }

    [Test]
    public void The_upload_route_carries_the_server_body_limit_so_the_server_refuses_a_bigger_body_before_reading_it()
    {
        var upload = _factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Single(endpoint => endpoint.RoutePattern.RawText == PicturePath.TrimStart('/')
                && endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods.Contains(HttpMethods.Put));

        upload.Metadata.GetMetadata<IRequestSizeLimitMetadata>()!.MaxRequestBodySize.ShouldBe(ProfilePictureRules.MaxBytes);
    }

    [Test]
    public async Task A_server_without_a_body_limit_still_never_reads_more_than_the_limit()
    {
        await using var unlimited = new DistillApiFactory();
        using var client = await unlimited.CreateSignedInClientAsync();
        var content = new ChunkedByteContent(MarkedJpeg(ProfilePictureRules.MaxBytes + 1));
        content.Headers.ContentType = new MediaTypeHeaderValue(ProfilePictureRules.MediaType);

        (await client.PutAsync(PicturePath, content)).StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);

        (await client.GetAsync(PicturePath)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task A_chunked_body_within_the_limit_is_stored()
    {
        var body = MarkedJpeg(ProfilePictureRules.MinBytes * 2);
        var content = new ChunkedByteContent(body);
        content.Headers.ContentType = new MediaTypeHeaderValue(ProfilePictureRules.MediaType);
        using var request = new HttpRequestMessage(HttpMethod.Put, PicturePath) { Content = content };
        request.Headers.TransferEncodingChunked = true;

        (await _client.SendAsync(request)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await _client.GetByteArrayAsync(PicturePath)).ShouldBe(body);
    }

    [Test]
    public async Task Without_a_session_every_route_is_401()
    {
        using var anonymous = _factory.CreateGuardedClient();

        (await anonymous.GetAsync(PicturePath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.PutAsync(PicturePath, Jpeg(MarkedJpeg(ProfilePictureRules.MinBytes)))).StatusCode
            .ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.DeleteAsync(PicturePath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_write_without_the_guard_header_is_403_and_changes_nothing()
    {
        var stored = MarkedJpeg(ProfilePictureRules.MinBytes * 2);
        await PutAsync(stored);
        using var unguarded = await _factory.CreateSignedInClientAsync(guarded: false);

        (await unguarded.PutAsync(PicturePath, Jpeg(ProfilePictureContentTests.Jpeg(ProfilePictureRules.MinBytes)))).StatusCode
            .ShouldBe(HttpStatusCode.Forbidden);
        (await unguarded.DeleteAsync(PicturePath)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await unguarded.GetByteArrayAsync(PicturePath)).ShouldBe(stored);
    }

    [Test]
    public async Task The_bytes_of_a_stored_and_read_picture_never_reach_the_log()
    {
        var picture = MarkedJpeg(ProfilePictureRules.MinBytes * 4);

        await PutAsync(picture);
        await _client.GetByteArrayAsync(PicturePath);
        await _client.DeleteAsync(PicturePath);

        _factory.Logs.Messages.ShouldNotBeEmpty();
        AssertNotLogged(picture);
    }

    private Task<HttpResponseMessage> PutAsync(byte[] body) => _client.PutAsync(PicturePath, Jpeg(body));

    private static ByteArrayContent Jpeg(byte[] body)
    {
        var content = new ByteArrayContent(body);
        content.Headers.ContentType = new MediaTypeHeaderValue(ProfilePictureRules.MediaType);
        return content;
    }

    private static byte[] MarkedJpeg(int length)
    {
        var bytes = ProfilePictureContentTests.Jpeg(length);
        Encoding.ASCII.GetBytes(Marker).CopyTo(bytes, ProfilePictureRules.StartMarker.Length);
        return bytes;
    }

    private void AssertNotLogged(byte[] body)
    {
        var text = string.Join("\n", _factory.Logs.AllText);
        text.ShouldNotContain(Marker);
        if (body.Length > 0)
        {
            text.ShouldNotContain(Convert.ToBase64String(body));
            text.ShouldNotContain(Convert.ToHexString(body), Case.Insensitive);
        }
    }
}
