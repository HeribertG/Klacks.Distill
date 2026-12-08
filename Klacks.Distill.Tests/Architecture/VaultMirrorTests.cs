// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.RegularExpressions;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Presentation.Vault;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

[TestFixture]
public sealed partial class VaultMirrorTests
{
    private const string ExtensionServiceKeysFile = "vault-service-keys.ts";
    private const string ExtensionLimitsFile = "limits.ts";
    private const string ExtensionContentScriptFile = "distill-page.ts";
    private const string ExtensionApiFile = "vault-api.ts";
    private const string UiVaultConstantsFile = "vault.constants.ts";
    private const string UiEntryHostsFile = "service-entry-hosts.constants.ts";
    private const string UiMessagePlatformFile = "message-platform.type.ts";
    private const string UiOpenButtonTemplateFile = "note-open-button.component.html";
    private const string ServiceKeysConstant = "VAULT_SERVICE_KEYS";
    private const string ChatKeysConstant = "VAULT_CHAT_SERVICE_KEYS";
    private const string EntryHostsConstant = "SERVICE_ENTRY_HOSTS";
    private const string AttributeConstant = "VAULT_SERVICE_ATTRIBUTE";
    private const string DeviceBaseConstant = "DEVICE_BASE";
    private const string NamedEntriesTerminator = "]);";

    [Test]
    public void The_extension_and_the_web_ui_list_exactly_the_server_service_keys()
    {
        var server = VaultServiceKeys.All.ToList();
        var extension = StringArray(ExtensionText("src", "shared", ExtensionServiceKeysFile), ServiceKeysConstant);
        var webUi = NamedPairs(UiText(UiConstants(UiEntryHostsFile)), EntryHostsConstant).Select(pair => pair.Key)
            .Concat(NamedPairs(UiText(UiConstants(UiVaultConstantsFile)), ChatKeysConstant).Select(pair => pair.Value))
            .ToList();

        extension.ShouldBe(server, ignoreOrder: true, $"{ExtensionServiceKeysFile} must list exactly the server's service keys");
        extension.Distinct().Count().ShouldBe(extension.Count, $"{ExtensionServiceKeysFile} lists a key twice");
        webUi.ShouldBe(server, ignoreOrder: true, $"{EntryHostsConstant} keys and {ChatKeysConstant} values must be exactly the server's service keys");
        webUi.Distinct().Count().ShouldBe(webUi.Count, $"{EntryHostsConstant} and {ChatKeysConstant} list a key twice");
    }

    [Test]
    public void The_web_ui_chat_keys_are_the_server_chat_keys_of_real_chat_platforms()
    {
        var pairs = NamedPairs(UiText(UiConstants(UiVaultConstantsFile)), ChatKeysConstant);
        var platforms = QuotedWords(UiText(Path.Combine(RepositoryPaths.UiRoot(),"src", "app", "domain", "models", "shared", UiMessagePlatformFile)));

        pairs.Select(pair => pair.Value).ToList()
            .ShouldBe(VaultServiceKeys.ChatKindKeys, ignoreOrder: true, $"{ChatKeysConstant} values must be the server's chat kind keys");
        foreach (var (platform, key) in pairs)
        {
            Enum.TryParse<SourceKind>(platform, out var kind).ShouldBeTrue($"{ChatKeysConstant} names '{platform}', which is no SourceKind");
            key.ShouldBe(VaultServiceKeys.KeyOf(kind), $"{ChatKeysConstant} maps '{platform}' to a key the server does not use for it");
            platforms.ShouldContain(platform, $"{platform} is no member of the web UI's message platforms");
        }
    }

    [Test]
    public void The_extension_numbers_are_the_server_numbers()
    {
        var constants = LiteralConstants(ExtensionText("src", "shared", ExtensionLimitsFile));
        var expected = new Dictionary<string, string>
        {
            ["KDF_ALGORITHM"] = VaultDefaults.KdfAlgorithm,
            ["KDF_MIN_ITERATIONS"] = Text(VaultDefaults.MinKdfIterations),
            ["KDF_MAX_ITERATIONS"] = Text(VaultDefaults.MaxKdfIterations),
            ["SALT_BYTES"] = Text(VaultDefaults.SaltBytes),
            ["IV_BYTES"] = Text(VaultDefaults.IvBytes),
            ["WRAPPED_KEY_BYTES"] = Text(VaultDefaults.WrappedKeyBytes),
            ["MIN_ENTRY_CIPHERTEXT_BYTES"] = Text(VaultDefaults.MinEntryCiphertextBytes),
            ["MAX_ENTRY_CIPHERTEXT_BYTES"] = Text(VaultDefaults.MaxEntryCiphertextBytes),
            ["MAX_DEVICE_NAME_LENGTH"] = Text(VaultDefaults.DeviceNameLength),
            ["MAX_PAIRING_CODE_INPUT_LENGTH"] = Text(VaultDefaults.PairingCodeInputLength),
        };

        foreach (var (name, value) in expected)
        {
            constants.ShouldContainKey(name, $"{ExtensionLimitsFile} has no literal constant {name}");
            constants[name].ShouldBe(value, $"{name} in {ExtensionLimitsFile} differs from the server's VaultDefaults");
        }

        var defaultIterations = int.Parse(constants["KDF_DEFAULT_ITERATIONS"], CultureInfo.InvariantCulture);
        defaultIterations.ShouldBeInRange(VaultDefaults.MinKdfIterations, VaultDefaults.MaxKdfIterations);
    }

    [Test]
    public void The_vault_attribute_is_the_same_in_the_content_script_and_the_web_ui()
    {
        var extension = ConstantLiteral(ExtensionText("src", "content", ExtensionContentScriptFile), AttributeConstant);
        var webUi = ConstantLiteral(UiText(UiConstants(UiVaultConstantsFile)), AttributeConstant);
        var template = UiText(Path.Combine(RepositoryPaths.UiRoot(),"src", "app", "presentation", "shared", "note-open-button", UiOpenButtonTemplateFile));

        extension.ShouldBe(webUi, $"{AttributeConstant} differs between the content script and {UiVaultConstantsFile}");
        template.ShouldContain($"[attr.{webUi}]", customMessage: $"{UiOpenButtonTemplateFile} does not bind [attr.{webUi}]");
    }

    [Test]
    public void The_device_route_prefix_is_the_one_the_extension_calls()
    {
        var deviceBase = ConstantLiteral(ExtensionText("src", "api", ExtensionApiFile), DeviceBaseConstant);

        deviceBase.ShouldBe(VaultRoutes.DevicePrefix);
    }

    [Test]
    public void The_web_ui_entry_hosts_are_the_hosts_of_the_server_entry_pages()
    {
        var webUi = NamedPairs(UiText(UiConstants(UiEntryHostsFile)), EntryHostsConstant)
            .ToDictionary(pair => pair.Key, pair => pair.Value);

        webUi.Keys.ShouldBe(KnownServices.All.Select(service => service.Key), ignoreOrder: true,
            $"{EntryHostsConstant} must have exactly one host per known service");
        foreach (var service in KnownServices.All)
        {
            webUi[service.Key].ShouldBe(new Uri(service.EntryUrl).Host, $"{EntryHostsConstant}['{service.Key}'] is not the host of its entry page");
        }
    }

    private static string UiConstants(string file) => Path.Combine(RepositoryPaths.UiRoot(),"src", "app", "domain", "constants", file);

    private static string ExtensionText(params string[] segments) => File.ReadAllText(Path.Combine([RepositoryPaths.ExtensionRoot(),.. segments]));

    private static string UiText(string path) => File.ReadAllText(path);

    private static string Text(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static List<string> StringArray(string source, string constant)
    {
        var match = Regex.Match(source, @$"\b{constant}\b[^=]*=\s*\[(?<body>.*?)\];", RegexOptions.Singleline);
        match.Success.ShouldBeTrue($"No array assignment of {constant} found");
        return QuotedWords(match.Groups["body"].Value);
    }

    private static List<KeyValuePair<string, string>> NamedPairs(string source, string constant)
    {
        var start = source.IndexOf($"{constant}:", StringComparison.Ordinal);
        start.ShouldBeGreaterThanOrEqualTo(0, $"No declaration of {constant} found");
        var end = source.IndexOf(NamedEntriesTerminator, start, StringComparison.Ordinal);
        end.ShouldBeGreaterThan(start, $"The entries of {constant} are not closed by '{NamedEntriesTerminator}'");
        var pairs = Pair().Matches(source[start..end])
            .Select(match => new KeyValuePair<string, string>(match.Groups["key"].Value, match.Groups["value"].Value))
            .ToList();
        pairs.ShouldNotBeEmpty($"{constant} has no entries");
        return pairs;
    }

    private static Dictionary<string, string> LiteralConstants(string source) =>
        Literal().Matches(source).ToDictionary(
            match => match.Groups["name"].Value,
            match => match.Groups["value"].Value.StartsWith('\'')
                ? match.Groups["value"].Value.Trim('\'')
                : match.Groups["value"].Value.Replace("_", string.Empty, StringComparison.Ordinal));

    private static string ConstantLiteral(string source, string name)
    {
        var match = Regex.Match(source, @$"\bconst {name}\s*=\s*'(?<value>[^']*)';");
        match.Success.ShouldBeTrue($"No string constant {name} found");
        return match.Groups["value"].Value;
    }

    private static List<string> QuotedWords(string source) =>
        Quoted().Matches(source).Select(match => match.Groups["word"].Value).ToList();

    [GeneratedRegex("'(?<word>[A-Za-z]+)'")]
    private static partial Regex Quoted();

    [GeneratedRegex(@"\['(?<key>[A-Za-z]+)',\s*'(?<value>[A-Za-z.\-]+)'\]")]
    private static partial Regex Pair();

    [GeneratedRegex(@"export const (?<name>[A-Z_]+)(?:: [^=]+)? = (?<value>'[^']*'|[0-9][0-9_]*);")]
    private static partial Regex Literal();
}
