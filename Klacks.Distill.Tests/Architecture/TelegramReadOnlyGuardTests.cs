// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// The source-text layer of the read-only promise (design 5.2): only the Telegram infrastructure folder touches the library; there,
/// every generated helper called is a read helper of the allow-list; no read, send, download or update helper is named anywhere;
/// <c>.Invoke(</c> appears only in the read-only client; the text field of a message is read only by the mapper; the log-out helper is
/// called in exactly one place; nothing derives from the read-only client or from the library's client except the read-only client;
/// nothing but the read-only client calls the library's own connect, and the wrapper connects only through the read-only connect
/// (Amendment D item 3); nobody sets a proxy or a socket factory.
/// </summary>
[TestFixture]
public partial class TelegramReadOnlyGuardTests
{
    private const string TelegramFolder = "Infrastructure/Telegram/";
    private const string ClientFile = "ReadOnlyTelegramClient.cs";
    private const string MapperFile = "TelegramMessageMapper.cs";
    private const string ConnectionFile = "WTelegramConnection.cs";

    private static readonly string[] AllowedHelpers =
    [
        "Messages_GetDialogs", "Messages_GetPinnedDialogs", "Messages_GetHistory", "Messages_Search", "Users_GetUsers",
        "Auth_SendCode", "Auth_ResendCode", "Auth_SignIn", "Account_GetPassword", "Auth_CheckPassword", "Auth_LogOut",
    ];

    private static readonly string[] ForbiddenEverywhere =
    [
        "ReadHistory(", "SendMessageAsync", "SendMediaAsync", "SendAlbumAsync", "ForwardMessagesAsync", "OpenChat(",
        "DownloadFileAsync", "UploadFileAsync", "Messages_GetAllDialogs", "OnUpdates", "OnOther", "OnOwnUpdates", "LoginUserIfNeeded",
        "LoginBotIfNeeded", "GetClientForDC", "MTProxyUrl", "TcpHandler",
    ];

    [Test]
    public void Only_the_telegram_folder_references_the_library()
    {
        var offenders = Files().Where(file => !file.Relative.StartsWith(TelegramFolder, StringComparison.Ordinal)
                && LibraryReference().IsMatch(file.Text))
            .Select(file => file.Relative)
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [Test]
    public void Every_generated_helper_called_in_the_telegram_folder_is_on_the_allow_list()
    {
        var offenders = Files().Where(file => file.Relative.StartsWith(TelegramFolder, StringComparison.Ordinal))
            .SelectMany(file => HelperCall().Matches(file.Text).Select(match => (file.Relative, Name: match.Groups["name"].Value)))
            .Where(call => !AllowedHelpers.Contains(call.Name))
            .Select(call => $"{call.Relative}: {call.Name}")
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [Test]
    public void No_read_send_download_update_or_network_helper_is_named_in_the_api_source()
    {
        var offenders = Files()
            .SelectMany(file => ForbiddenEverywhere.Where(token => file.Text.Contains(token, StringComparison.Ordinal))
                .Select(token => $"{file.Relative}: {token}"))
            .Concat(Files().Where(file => LoginCall().IsMatch(file.Text)).Select(file => $"{file.Relative}: .Login("))
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [Test]
    public void Only_the_read_only_client_calls_invoke_in_the_telegram_folder()
    {
        var offenders = Files().Where(file => file.Relative.StartsWith(TelegramFolder, StringComparison.Ordinal)
                && Path.GetFileName(file.Relative) != ClientFile && InvokeCall().IsMatch(file.Text))
            .Select(file => file.Relative)
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [Test]
    public void Only_the_mapper_reads_the_text_of_a_message()
    {
        var offenders = Files().Where(file => file.Relative.StartsWith(TelegramFolder, StringComparison.Ordinal)
                && Path.GetFileName(file.Relative) != MapperFile && MessageTextField().IsMatch(file.Text))
            .Select(file => file.Relative)
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [Test]
    public void The_log_out_is_called_in_exactly_one_place()
    {
        var callers = Files().Where(file => LogOutCall().IsMatch(file.Text)).Select(file => Path.GetFileName(file.Relative)).ToList();

        callers.ShouldBe([ConnectionFile]);
    }

    [Test]
    public void Nothing_calls_the_library_connect_and_the_wrapper_connects_only_through_the_read_only_client()
    {
        var offenders = Files().Where(file => Path.GetFileName(file.Relative) != ClientFile && LibraryConnectCall().IsMatch(file.Text))
            .Select(file => file.Relative)
            .ToList();
        var wrapper = Files().Single(file => Path.GetFileName(file.Relative) == ConnectionFile);

        offenders.ShouldBeEmpty();
        ReadOnlyConnectCall().Matches(wrapper.Text).Count.ShouldBe(1);
    }

    [TestCase("await client.ConnectAsync();", true)]
    [TestCase("await Client.ConnectAsync( );", true)]
    [TestCase("await _client.ConnectAsync(true);", true)]
    [TestCase("await base.ConnectAsync(quickResume: false);", true)]
    [TestCase("await ConnectAsync();", true)]
    [TestCase("await connection.ConnectAsync(cancellationToken);", false)]
    [TestCase("public Task ConnectAsync(CancellationToken cancellationToken) =>", false)]
    [TestCase("await _client.ConnectReadOnlyAsync();", false)]
    public void The_connect_check_tells_the_library_connect_from_the_connection_connect(string source, bool libraryCall)
    {
        LibraryConnectCall().IsMatch(source).ShouldBe(libraryCall);
    }

    [Test]
    public void The_log_out_helper_is_called_nowhere_yet_and_never_outside_the_wrapper()
    {
        var callers = Files().Where(file => LogOutCall().IsMatch(file.Text)).Select(file => Path.GetFileName(file.Relative)).ToList();

        callers.ShouldAllBe(caller => caller == ConnectionFile);
    }

    [Test]
    [Ignore("Tasks 5 and 6 add the two callers")]
    public void Only_the_sign_in_completion_and_the_account_session_ask_a_connection_to_log_out()
    {
        var callers = Files().Where(file => LogOutAsyncCall().IsMatch(file.Text)).Select(file => Path.GetFileName(file.Relative)).Order().ToList();

        callers.ShouldBe(["TelegramAccountSession.cs", "TelegramSignInCompletion.cs"]);
    }

    [Test]
    public void Nothing_derives_from_the_read_only_client_and_only_it_derives_from_the_library_client()
    {
        Files().Where(file => DerivesFromReadOnlyClient().IsMatch(file.Text)).ShouldBeEmpty();
        Files().Where(file => DerivesFromLibraryClient().IsMatch(file.Text)).Select(file => Path.GetFileName(file.Relative))
            .ShouldBe([ClientFile]);
    }

    [TestCase("await client.Messages_ReadHistory(peer, 1);", false)]
    [TestCase("await client.Messages_GetHistory(peer, offset_id: 1);", true)]
    public void The_helper_check_sees_a_call(string source, bool allowed)
    {
        var names = HelperCall().Matches(source).Select(match => match.Groups["name"].Value).ToList();

        names.ShouldHaveSingleItem();
        AllowedHelpers.Contains(names[0]).ShouldBe(allowed);
    }

    [TestCase("public class ReadOnlyTelegramClient : Client")]
    [TestCase("public sealed class Other(int a) : WTelegram.Client(a)")]
    public void The_derivation_check_sees_a_subclass_of_the_library_client(string source)
    {
        DerivesFromLibraryClient().IsMatch(source).ShouldBeTrue();
    }

    [TestCase("using TL;")]
    [TestCase("using static WTelegram.Helpers;")]
    [TestCase("var peer = new TL.InputPeerSelf();")]
    public void The_library_check_sees_a_reference(string source)
    {
        LibraryReference().IsMatch(source).ShouldBeTrue();
    }

    private static IEnumerable<(string Relative, string Text)> Files() =>
        RepositoryPaths.ApiSourceFiles()
            .Select(path => (RepositoryPaths.Relative(path).Replace('\\', '/'), File.ReadAllText(path)));

    [GeneratedRegex(@"\busing\s+(?:static\s+)?(?:TL|WTelegram)\b|\b(?:TL|WTelegram)\.[A-Z]")]
    private static partial Regex LibraryReference();

    [GeneratedRegex(@"\b(?<name>[A-Z][a-z]+_[A-Z]\w*)\s*\(")]
    private static partial Regex HelperCall();

    [GeneratedRegex(@"\.Login\s*\(")]
    private static partial Regex LoginCall();

    [GeneratedRegex(@"\.Invoke\s*\(")]
    private static partial Regex InvokeCall();

    [GeneratedRegex(@"\.message\b")]
    private static partial Regex MessageTextField();

    [GeneratedRegex(@"\bAuth_LogOut\s*\(")]
    private static partial Regex LogOutCall();

    [GeneratedRegex(@"\bbase\.ConnectAsync\s*\(|\bConnectAsync\s*\(\s*(?:\)|true\b|false\b|quickResume\b)")]
    private static partial Regex LibraryConnectCall();

    [GeneratedRegex(@"\.ConnectReadOnlyAsync\s*\(\s*\)")]
    private static partial Regex ReadOnlyConnectCall();

    [GeneratedRegex(@"[Cc]onnection\.LogOutAsync\s*\(")]
    private static partial Regex LogOutAsyncCall();

    [GeneratedRegex(@":\s*ReadOnlyTelegramClient\b")]
    private static partial Regex DerivesFromReadOnlyClient();

    [GeneratedRegex(@"\)\s*:\s*(?:WTelegram\.)?Client\s*\(|class\s+\w+\s*:\s*(?:WTelegram\.)?Client\b")]
    private static partial Regex DerivesFromLibraryClient();
}
