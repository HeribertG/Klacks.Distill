// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Security;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The key ring with a certificate (login design §10.4): in the internet mode the start check names a missing folder, a missing or
/// unusable certificate (wrong password, no private key) and a key file in the folder that no certificate protects; with a usable
/// certificate a key written by one start is encrypted with it (the file holds no key in the clear) and read back by the next start.
/// </summary>
[TestFixture]
public class KeyRingProtectionTests
{
    private const string Password = "certificate-password-3f9b";
    private const string Secret = "mailbox-password-7c2a";
    private const string Purpose = "Klacks.Distill.Tests.KeyRing";
    private const string ModeKey = "Distill:Deployment:Mode";
    private const string InternetMode = "Internet";
    private const string KeyFilePattern = "key-*.xml";
    private const string ClearKeyWarning = "unencrypted";

    private string _folder = null!;

    [SetUp]
    public void SetUp() => _folder = Path.Combine(Path.GetTempPath(), $"distill-keyring-{Guid.NewGuid():N}");

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Test]
    public void A_usable_certificate_and_a_clean_folder_have_no_problem()
    {
        var certificate = TestKeyRingCertificate.Write(_folder, Password);

        KeyRingProtectionCheck.FindProblems(Path.Combine(_folder, "keyring"), certificate, Password, out var loaded).ShouldBeEmpty();
        loaded.ShouldNotBeNull();
    }

    [Test]
    public void Every_missing_setting_is_named()
    {
        KeyRingProtectionCheck.FindProblems(null, null, null, out var loaded).ShouldBe(
        [
            KeyRingProtectionCheck.KeyRingPathMissingProblem,
            KeyRingProtectionCheck.CertificateMissingProblem,
        ]);
        loaded.ShouldBeNull();
    }

    [Test]
    public void A_wrong_password_a_missing_file_or_a_certificate_without_private_key_is_unusable()
    {
        var withKey = TestKeyRingCertificate.Write(Path.Combine(_folder, "with-key"), Password);
        var withoutKey = TestKeyRingCertificate.Write(Path.Combine(_folder, "without-key"), withPrivateKey: false);

        KeyRingProtectionCheck.Load(withKey, "wrong").ShouldBeNull();
        KeyRingProtectionCheck.Load(Path.Combine(_folder, "missing.pfx"), null).ShouldBeNull();
        KeyRingProtectionCheck.Load(withoutKey, null).ShouldBeNull();
        KeyRingProtectionCheck.FindProblems(_folder, withKey, "wrong", out _).ShouldBe([KeyRingProtectionCheck.CertificateUnusableProblem]);
    }

    [Test]
    public void The_internet_mode_writes_keys_encrypted_with_the_certificate_and_reads_them_back_on_the_next_start()
    {
        var keyRing = Path.Combine(_folder, "keyring");
        var certificate = TestKeyRingCertificate.Write(_folder, Password);
        var configuration = Configuration(keyRing, certificate);

        string protectedSecret;
        using (var first = Provider(configuration))
        {
            protectedSecret = first.GetRequiredService<IDataProtectionProvider>().CreateProtector(Purpose).Protect(Secret);
        }

        var keyFiles = Directory.GetFiles(keyRing, KeyFilePattern);
        keyFiles.ShouldNotBeEmpty();
        keyFiles.ShouldAllBe(file => File.ReadAllText(file).Contains("EncryptedXmlDecryptor")
            && !File.ReadAllText(file).Contains(ClearKeyWarning));
        KeyRingProtectionCheck.FindProblems(keyRing, certificate, Password, out _).ShouldBeEmpty();

        using var second = Provider(configuration);
        second.GetRequiredService<IDataProtectionProvider>().CreateProtector(Purpose).Unprotect(protectedSecret).ShouldBe(Secret);
    }

    [Test]
    public void The_internet_mode_refuses_to_register_without_a_certificate()
    {
        var configuration = Configuration(Path.Combine(_folder, "keyring"), null);

        Should.Throw<InvalidOperationException>(() => new ServiceCollection().AddDistillDataProtection(configuration))
            .Message.ShouldContain(KeyRingProtectionCheck.CertificateMissingProblem);
    }

    private static IConfiguration Configuration(string keyRing, string? certificate) => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            [ModeKey] = InternetMode,
            [DataProtectionSetup.KeyRingPathKey] = keyRing,
            [DataProtectionSetup.CertificatePathKey] = certificate,
            [DataProtectionSetup.CertificatePasswordKey] = Password,
        })
        .Build();

    private static ServiceProvider Provider(IConfiguration configuration) =>
        new ServiceCollection().AddLogging().AddDistillDataProtection(configuration).BuildServiceProvider();
}
