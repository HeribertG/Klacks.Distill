// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Klacks.Distill.Api.Infrastructure.LinkedDevices.Install;
using Shouldly;

namespace Klacks.Distill.Tests.LinkedDevices.Install;

[TestFixture]
public sealed class SignalHelperDownloaderTests
{
    private const string Name = "SHA256SUMS";
    private const long Limit = 1024;

    private FakeReleaseHttpHandler _handler = null!;
    private string _folder = null!;
    private string _target = null!;

    [SetUp]
    public void SetUp()
    {
        _handler = new FakeReleaseHttpHandler();
        _folder = Path.Combine(Path.GetTempPath(), $"distill-sm-download-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_folder);
        _target = Path.Combine(_folder, Name);
    }

    [TearDown]
    public void TearDown()
    {
        _handler.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Test]
    public async Task A_redirect_to_the_release_download_host_is_followed_and_the_file_hashed()
    {
        new FakeSignalRelease().ServeOn(_handler);

        var download = await DownloadAsync();

        download.Kind.ShouldBe(SignalHelperDownloadKind.Done);
        download.Sha256.ShouldBe(FakeSignalRelease.Hash(new FakeSignalRelease().Checksums));
        File.ReadAllBytes(_target).ShouldBe(new FakeSignalRelease().Checksums);
    }

    [TestCase("https://evil.example/SHA256SUMS")]
    [TestCase("http://release-assets.githubusercontent.com/SHA256SUMS")]
    [TestCase("https://release-assets.githubusercontent.com:8443/SHA256SUMS")]
    [TestCase("https://user@release-assets.githubusercontent.com/SHA256SUMS")]
    public async Task A_redirect_off_https_or_to_a_foreign_host_is_refused_and_not_followed(string location)
    {
        _handler.Redirect(FakeSignalRelease.Address(Name), location);

        (await DownloadAsync()).Kind.ShouldBe(SignalHelperDownloadKind.ForeignHost);
        _handler.Asked.ShouldBe([FakeSignalRelease.Address(Name)]);
        File.Exists(_target).ShouldBeFalse();
    }

    [Test]
    public async Task A_draft_or_missing_release_answers_not_found()
    {
        (await DownloadAsync()).Kind.ShouldBe(SignalHelperDownloadKind.NotFound);
    }

    [Test]
    public async Task Another_status_fails()
    {
        _handler.Answers[FakeSignalRelease.Address(Name)] = () => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
        (await DownloadAsync()).Kind.ShouldBe(SignalHelperDownloadKind.Failed);
    }

    [Test]
    public async Task An_announced_length_over_the_limit_is_refused_before_reading()
    {
        _handler.Serve(FakeSignalRelease.Address(Name), new byte[Limit + 1]);
        (await DownloadAsync()).Kind.ShouldBe(SignalHelperDownloadKind.TooLarge);
        File.Exists(_target).ShouldBeFalse();
    }

    [Test]
    public async Task A_body_over_the_limit_without_a_length_is_cut_while_reading()
    {
        _handler.Answers[FakeSignalRelease.Address(Name)] = () =>
            new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new UnknownLengthStream(new byte[Limit + 1])) };
        (await DownloadAsync()).Kind.ShouldBe(SignalHelperDownloadKind.TooLarge);
    }

    [Test]
    public async Task An_endless_redirect_chain_fails()
    {
        _handler.Redirect(FakeSignalRelease.Address(Name), FakeSignalRelease.Address(Name));
        (await DownloadAsync()).Kind.ShouldBe(SignalHelperDownloadKind.Failed);
    }

    [Test]
    public async Task A_network_error_fails()
    {
        _handler.Answers[FakeSignalRelease.Address(Name)] = () => throw new HttpRequestException("down");
        (await DownloadAsync()).Kind.ShouldBe(SignalHelperDownloadKind.Failed);
    }

    private Task<SignalHelperDownload> DownloadAsync() =>
        new SignalHelperDownloader(_handler.Factory()).DownloadAsync(FakeSignalRelease.Tag, Name, _target, Limit, CancellationToken.None);
}
