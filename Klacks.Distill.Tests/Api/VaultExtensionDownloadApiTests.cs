// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Mime;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Tests.Integration;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The download of the vault extension on the real server: the signed-in owner gets the packed extension of the installed release as
/// an attachment, without a session or with a device token of the extension it is 401, and an installation without the packed file
/// (a development checkout) answers 404.
/// </summary>
[TestFixture]
public class VaultExtensionDownloadApiTests
{
    private const string DownloadPath = "/api/vault/extension";
    private const string ZipPathKey = VaultExtensionOptions.SectionName + ":" + nameof(VaultExtensionOptions.ZipPath);
    private const string FileName = "distill-vault-extension.zip";
    private const string Attachment = "attachment";
    private const string NoStore = "no-store";
    private static readonly byte[] PackageBytes = [0x50, 0x4b, 0x03, 0x04, 0x14, 0x00, 0x00, 0x00, 0x08, 0x00];

    private string _folder = null!;
    private DistillApiFactory _withPackage = null!;
    private DistillApiFactory _withoutPackage = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _folder = Directory.CreateTempSubdirectory("distill-vault-extension-").FullName;
        var package = Path.Combine(_folder, FileName);
        await File.WriteAllBytesAsync(package, PackageBytes);
        _withPackage = DistillApiFactory.StartOnKestrel(settings: new Dictionary<string, string?> { [ZipPathKey] = package });
        _withoutPackage = DistillApiFactory.StartOnKestrel(
            settings: new Dictionary<string, string?> { [ZipPathKey] = Path.Combine(_folder, "missing.zip") });
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _withPackage.Dispose();
        _withoutPackage.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task The_signed_in_owner_gets_the_packed_extension_as_an_attachment_that_is_never_stored_by_a_cache()
    {
        using var owner = await _withPackage.CreateSignedInClientAsync();

        var response = await owner.GetAsync(DownloadPath);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.ShouldBe(MediaTypeNames.Application.Zip);
        response.Content.Headers.ContentDisposition?.DispositionType.ShouldBe(Attachment);
        response.Content.Headers.ContentDisposition?.FileName?.Trim('"').ShouldBe(FileName);
        response.Headers.CacheControl?.ToString().ShouldContain(NoStore);
        (await response.Content.ReadAsByteArrayAsync()).ShouldBe(PackageBytes);
    }

    [Test]
    public async Task Without_a_session_or_with_a_device_token_it_is_401()
    {
        using var anonymous = _withPackage.CreateGuardedClient();
        (await anonymous.GetAsync(DownloadPath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        using var extension = VaultApiTestSupport.CreateExtensionClient(_withPackage);
        var plainKey = await VaultApiTestSupport.PairAsync(extension);
        var response = await extension.SendAsync(VaultApiTestSupport.Request(HttpMethod.Get, DownloadPath, plainKey));
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task An_installation_without_the_packed_extension_answers_404()
    {
        using var owner = await _withoutPackage.CreateSignedInClientAsync();

        (await owner.GetAsync(DownloadPath)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
