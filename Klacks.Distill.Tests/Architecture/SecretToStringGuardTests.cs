// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Mcp;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Models;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// No record of the application or domain layer or of the Telegram, linked-device, Mastodon, network, Hacker News, owner notification
/// Discourse (read and authorisation) or Misskey infrastructure prints a secret: for every record
/// with a public string or <c>byte[]</c> member (property or field, settable, init-only or get-only with a backing field) whose name
/// ends in Password, Token, Secret, ApiKey, Code, ApiHash, Session, SessionBase64, PhoneNumber, PhoneCodeHash, StoreKey, IdKey,
/// StoreKeyBase64, LinkData, PairingCode, Phone, ProtectedKey, Nonce, PlainKey, Iv, Ciphertext, Salt or WrappedKey (directly, or on a class or
/// record it holds), the generated <c>ToString()</c> must not contain a string member's value, and must not print a <c>byte[]</c>
/// member at all (a record prints an array only by its type name, so the bytes themselves can never be matched; any printed form of
/// the member is refused). A record that carries a secret overrides <c>PrintMembers</c> and leaves the secret out.
/// </summary>
[TestFixture]
public class SecretToStringGuardTests
{
    private const string Marker = "secret-value-marker-7f3e";
    private const string CloneMethodName = "<Clone>$";
    private const string BackingFieldFormat = "<{0}>k__BackingField";
    private const string PrintedMemberFormat = "{0} = ";
    private const string VaultServiceName = "instagram";
    private const string VaultKdfName = "PBKDF2-SHA256";
    private const int VaultEntryVersion = 2;
    private const int VaultKeyVersion = 3;
    private const int VaultKdfIterations = 1_000_000;

    private static readonly string[] SecretSuffixes =
    [
        "Password", "Token", "Secret", "ApiKey", "Code", "ApiHash", "Session", "SessionBase64", "PhoneNumber", "PhoneCodeHash", "StoreKey",
        "IdKey", "StoreKeyBase64", "LinkData", "PairingCode", "Phone", "ProtectedKey", "Nonce", "PlainKey", "Iv", "Ciphertext", "Salt",
        "WrappedKey",
    ];

    private static readonly string[] ScannedNamespaces =
    [
        "Klacks.Distill.Api.Application", "Klacks.Distill.Api.Domain", "Klacks.Distill.Api.Infrastructure.Telegram",
        "Klacks.Distill.Api.Infrastructure.LinkedDevices", "Klacks.Distill.Api.Infrastructure.Mastodon",
        "Klacks.Distill.Api.Infrastructure.Network", "Klacks.Distill.Api.Infrastructure.HackerNews",
        "Klacks.Distill.Api.Infrastructure.OwnerNotifications",
        "Klacks.Distill.Api.Infrastructure.Discourse", "Klacks.Distill.Api.Infrastructure.DiscourseAuthorisation",
        "Klacks.Distill.Api.Infrastructure.Misskey",
    ];

    [Test]
    public void No_record_prints_a_secret_in_its_string_form()
    {
        var records = typeof(RenewSlackTokenCommand).Assembly.GetTypes()
            .Where(type => IsRecord(type) && !type.ContainsGenericParameters
                && ScannedNamespaces.Any(scanned => type.Namespace?.StartsWith(scanned, StringComparison.Ordinal) == true))
            .ToList();

        var offenders = records
            .Where(type => SecretMembers(type).Any() || HeldSecretHolders(type).Any())
            .Where(type => PrintsSecret(type))
            .Select(type => type.FullName)
            .ToList();

        records.ShouldNotBeEmpty();
        offenders.ShouldBeEmpty("Override PrintMembers in these records so that ToString() leaves the secret out.");
    }

    [Test]
    public void The_guard_scans_the_records_of_the_owner_notification_bot()
    {
        typeof(RenewSlackTokenCommand).Assembly.GetTypes()
            .Where(type => IsRecord(type) && ScannedNamespaces.Any(scanned => type.Namespace?.StartsWith(scanned, StringComparison.Ordinal) == true))
            .Select(type => type.Name)
            .ShouldContain("TelegramBotSendBody");
    }

    [Test]
    public void The_guard_scans_the_misskey_records_and_sees_the_token_of_the_check_answer()
    {
        var misskey = typeof(RenewSlackTokenCommand).Assembly.GetTypes()
            .Where(type => IsRecord(type) && type.Namespace == "Klacks.Distill.Api.Infrastructure.Misskey")
            .ToList();

        misskey.Select(type => type.Name).ShouldContain("MisskeyCheckAnswer");
        misskey.Select(type => type.Name).ShouldContain("MisskeyServerInfo");
        misskey.Where(type => ScannedNamespaces.Any(scanned => type.Namespace!.StartsWith(scanned, StringComparison.Ordinal)))
            .Count().ShouldBe(misskey.Count);
        SecretMembers(misskey.Single(type => type.Name == "MisskeyCheckAnswer")).Select(member => member.Name).ShouldBe(["Token"]);
    }

    [Test]
    public void The_guard_sees_the_commands_that_carry_a_secret()
    {
        SecretMembers(typeof(RenewSlackTokenCommand)).Select(member => member.Name).ShouldBe(["UserToken"]);
        SecretMembers(typeof(ChangeSourceAccountPasswordCommand)).Select(member => member.Name).ShouldBe(["Password"]);
        SecretMembers(typeof(McpTokenCreated)).Select(member => member.Name).ShouldBe(["PlainKey"]);
        SecretMembers(typeof(McpGeneratedToken)).Select(member => member.Name).ShouldBe(["PlainKey"]);
    }

    [Test]
    public void The_guard_sees_the_vault_resources_that_carry_bytes()
    {
        SecretMembers(typeof(DeviceVaultView)).Select(member => member.Name).ShouldBe(["KdfSalt", "WrapIv", "WrappedKey"], ignoreOrder: true);
        SecretMembers(typeof(DeviceVaultEntry)).Select(member => member.Name).ShouldBe(["Iv", "Ciphertext"], ignoreOrder: true);
        SecretMembers(typeof(VaultOverview)).ShouldBeEmpty();
        SecretMembers(typeof(VaultDeviceSummary)).ShouldBeEmpty();
    }

    [Test]
    public void The_string_form_of_the_vault_view_and_its_entries_prints_no_nonce_salt_ciphertext_or_wrapped_key()
    {
        var bytes = Encoding.UTF8.GetBytes(Marker);
        var entry = new DeviceVaultEntry(Guid.NewGuid(), VaultServiceName, VaultEntryVersion, bytes, bytes, DateTime.UtcNow);
        var view = new DeviceVaultView(Guid.NewGuid(), true, VaultKeyVersion, VaultKdfName, VaultKdfIterations, bytes, bytes, bytes, [entry]);

        foreach (var text in new[] { entry.ToString(), view.ToString() })
        {
            text.ShouldNotContain(Marker);
            foreach (var member in new[] { "Iv", "Ciphertext", "KdfSalt", "WrapIv", "WrappedKey" })
            {
                text.ShouldNotContain(string.Format(PrintedMemberFormat, member));
            }
        }

        entry.ToString().ShouldContain(VaultServiceName);
        view.ToString().ShouldContain(nameof(DeviceVaultView.KeyVersion));
    }

    [Test]
    public void The_string_form_of_an_mcp_token_leaves_out_hash_suffix_and_label()
    {
        var token = new McpAccessToken { Label = Marker + "-label", TokenHash = Marker + "-hash", DisplaySuffix = Marker + "-suffix" };

        var text = token.ToString();

        text.ShouldNotContain(Marker);
    }

    [TestCase(typeof(PrintedDeviceCode), true)]
    [TestCase(typeof(PrintedNonce), true)]
    [TestCase(typeof(PrintedProtectedKey), true)]
    [TestCase(typeof(PrintedCiphertext), true)]
    [TestCase(typeof(PrintedWrapIv), true)]
    [TestCase(typeof(PrintedKdfSalt), true)]
    [TestCase(typeof(HiddenWrappedKey), false)]
    [TestCase(typeof(HiddenDeviceCode), false)]
    [TestCase(typeof(PrintedByteSession), true)]
    [TestCase(typeof(PrintedByteSessionField), true)]
    [TestCase(typeof(PrintedGetOnlyApiHash), true)]
    [TestCase(typeof(PrintedInitOnlyPhoneNumber), true)]
    [TestCase(typeof(HolderOfGetOnlySecret), true)]
    [TestCase(typeof(HiddenByteSession), false)]
    [TestCase(typeof(HiddenGetOnlyApiHash), false)]
    public void The_guard_catches_each_shape_of_a_printed_secret(Type sample, bool printed)
    {
        (SecretMembers(sample).Any() || HeldSecretHolders(sample).Any()).ShouldBeTrue();
        PrintsSecret(sample).ShouldBe(printed);
    }

    private static bool PrintsSecret(Type type)
    {
        var instance = RuntimeHelpers.GetUninitializedObject(type);
        var printedArrays = FillSecrets(instance).ToList();
        foreach (var holder in HeldSecretHolders(type))
        {
            var held = RuntimeHelpers.GetUninitializedObject(holder.Type);
            printedArrays.AddRange(FillSecrets(held));
            holder.Set(instance, held);
        }

        var text = instance.ToString() ?? string.Empty;
        return text.Contains(Marker, StringComparison.Ordinal)
            || printedArrays.Any(name => text.Contains(string.Format(PrintedMemberFormat, name), StringComparison.Ordinal));
    }

    private static IEnumerable<string> FillSecrets(object instance)
    {
        foreach (var member in SecretMembers(instance.GetType()))
        {
            if (member.Type == typeof(string))
            {
                member.Set(instance, Marker);
            }
            else
            {
                member.Set(instance, Encoding.UTF8.GetBytes(Marker));
                yield return member.Name;
            }
        }
    }

    private static IEnumerable<WritableMember> SecretMembers(Type type) =>
        Members(type).Where(member => (member.Type == typeof(string) || member.Type == typeof(byte[]))
            && SecretSuffixes.Any(suffix => member.Name.EndsWith(suffix, StringComparison.Ordinal)));

    private static IEnumerable<WritableMember> HeldSecretHolders(Type type) =>
        Members(type).Where(member => member.Type.IsClass && member.Type != typeof(string) && member.Type != typeof(byte[])
            && !member.Type.ContainsGenericParameters && SecretMembers(member.Type).Any());

    private static IEnumerable<WritableMember> Members(Type type)
    {
        foreach (var property in type.GetProperties(BindingFlags.Instance | BindingFlags.Public))
        {
            if (property.CanWrite)
            {
                yield return new WritableMember(property.Name, property.PropertyType, property.SetValue);
            }
            else if (type.GetField(string.Format(BackingFieldFormat, property.Name), BindingFlags.Instance | BindingFlags.NonPublic) is { } backing)
            {
                yield return new WritableMember(property.Name, property.PropertyType, backing.SetValue);
            }
        }

        foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public))
        {
            yield return new WritableMember(field.Name, field.FieldType, field.SetValue);
        }
    }

    private static bool IsRecord(Type type) =>
        type.IsClass && type.GetMethod(CloneMethodName, BindingFlags.Instance | BindingFlags.Public) is not null;

    private sealed record WritableMember(string Name, Type Type, Action<object?, object?> Set);

    private sealed record PrintedDeviceCode(string DeviceCode);

    private sealed record PrintedNonce(string Nonce);

    private sealed record PrintedProtectedKey(string ProtectedKey);

    private sealed record PrintedCiphertext(byte[] Ciphertext);

    private sealed record PrintedWrapIv(byte[] WrapIv);

    private sealed record PrintedKdfSalt(byte[]? KdfSalt);

    private sealed record HiddenWrappedKey(byte[]? WrappedKey)
    {
        private bool PrintMembers(StringBuilder builder) => false;
    }

    private sealed record HiddenDeviceCode(string DeviceCode)
    {
        private bool PrintMembers(StringBuilder builder) => false;
    }

    private sealed record PrintedByteSession(byte[] Session);

    private sealed record PrintedByteSessionField
    {
        public byte[] RawSession = [];
    }

    private sealed record PrintedGetOnlyApiHash
    {
        public string ApiHash { get; } = string.Empty;
    }

    private sealed record PrintedInitOnlyPhoneNumber
    {
        public string PhoneNumber { get; init; } = string.Empty;
    }

    private sealed record HolderOfGetOnlySecret
    {
        public PrintedGetOnlyApiHash Held { get; } = new();
    }

    private sealed record HiddenByteSession(byte[] Session)
    {
        private bool PrintMembers(StringBuilder builder) => false;
    }

    private sealed record HiddenGetOnlyApiHash
    {
        public string ApiHash { get; } = string.Empty;

        private bool PrintMembers(StringBuilder builder) => false;
    }
}
