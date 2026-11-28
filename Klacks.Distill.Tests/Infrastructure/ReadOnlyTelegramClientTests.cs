// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Telegram;
using Klacks.Distill.Tests.Telegram;
using Shouldly;
using TL;
using WTelegram;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The runtime allow-list (owner decision 4): the read-only client refuses every request that is not on the list of its purpose before
/// anything is sent, unwraps the library's wrapper requests and checks what they carry, lets the log-out through only inside the
/// explicit log-out scope of a sign-in or a removal, keeps updates disabled on whatever data-centre session is current, and writes no
/// session file.
/// </summary>
[TestFixture]
public class ReadOnlyTelegramClientTests
{
    private const string DcSessionField = "_dcSession";
    private const string WithoutUpdatesField = "withoutUpdates";
    private const string SessionFileName = "WTelegram.session";
    private const string SessionPathnameKey = "session_pathname";
    private const string NoSocket = "A test never opens a socket to Telegram.";

    private static IEnumerable<TestCaseData> RefusedForEveryPurpose() =>
        from method in TelegramRefusedMethods.All
        from purpose in Enum.GetValues<TelegramConnectionPurpose>()
        select new TestCaseData(method.Key, purpose).SetName($"{method.Key} is refused for {purpose}");

    [TestCaseSource(nameof(RefusedForEveryPurpose))]
    public async Task A_refused_method_never_leaves_the_client(string method, TelegramConnectionPurpose purpose)
    {
        var script = new TelegramScript();
        using var client = new ScriptedTelegramClient(script, purpose);

        var exception = await Should.ThrowAsync<TelegramMethodRefusedException>(() => TelegramRefusedMethods.All[method](client));
        var inScope = await Should.ThrowAsync<TelegramMethodRefusedException>(
            () => client.InLogOutScopeAsync(async () => { await TelegramRefusedMethods.All[method](client); return true; }));

        exception.RequestName.ShouldNotBeNullOrWhiteSpace();
        inScope.RequestName.ShouldBe(exception.RequestName);
        script.Sent.ShouldBeEmpty();
    }

    [Test]
    public async Task The_pass_may_read_the_chat_list_history_search_and_itself()
    {
        var script = new TelegramScript()
            .Answer<TL.Methods.Messages_GetDialogs>(_ => new Messages_Dialogs { dialogs = [], messages = [], chats = [], users = [] })
            .Answer<TL.Methods.Messages_GetPinnedDialogs>(_ => new Messages_PeerDialogs { dialogs = [], messages = [], chats = [], users = [] })
            .Answer<TL.Methods.Messages_GetHistory>(_ => new Messages_Messages { messages = [], chats = [], users = [] })
            .Answer<TL.Methods.Messages_Search>(_ => new Messages_Messages { messages = [], chats = [], users = [] })
            .Answer<TL.Methods.Users_GetUsers>(_ => Array.Empty<UserBase>());
        using var client = new ScriptedTelegramClient(script, TelegramConnectionPurpose.Pass);

        await client.Messages_GetDialogs(limit: 1, folder_id: 0, exclude_pinned: true);
        await client.Messages_GetPinnedDialogs(0);
        await client.Messages_GetHistory(InputPeer.Self, offset_id: 1, add_offset: -1, limit: 1, min_id: 1);
        await client.Messages_Search(InputPeer.Self, string.Empty, new InputMessagesFilterMyMentions(), limit: 1, min_id: 1);
        await client.Users_GetUsers(InputUser.Self);

        script.Sent.Select(request => request.GetType().Name)
            .ShouldBe(["Messages_GetDialogs", "Messages_GetPinnedDialogs", "Messages_GetHistory", "Messages_Search", "Users_GetUsers"]);
    }

    [TestCase(TelegramConnectionPurpose.Test)]
    [TestCase(TelegramConnectionPurpose.Removal)]
    [TestCase(TelegramConnectionPurpose.SignIn)]
    public async Task Reading_the_chat_list_is_refused_outside_a_pass(TelegramConnectionPurpose purpose)
    {
        var script = new TelegramScript();
        using var client = new ScriptedTelegramClient(script, purpose);

        await Should.ThrowAsync<TelegramMethodRefusedException>(() => client.Messages_GetDialogs(limit: 1, folder_id: 0, exclude_pinned: true));
        await Should.ThrowAsync<TelegramMethodRefusedException>(() => client.Messages_GetHistory(InputPeer.Self, limit: 1));
        script.Sent.ShouldBeEmpty();
    }

    [TestCase(TelegramConnectionPurpose.Pass)]
    [TestCase(TelegramConnectionPurpose.Test)]
    [TestCase(TelegramConnectionPurpose.Removal)]
    public async Task The_sign_in_requests_are_refused_outside_a_sign_in(TelegramConnectionPurpose purpose)
    {
        var script = new TelegramScript();
        using var client = new ScriptedTelegramClient(script, purpose);

        await Should.ThrowAsync<TelegramMethodRefusedException>(() => client.Auth_SendCode("+41790000000", 12345, "hash", new CodeSettings()));
        await Should.ThrowAsync<TelegramMethodRefusedException>(() => client.Auth_SignIn("+41790000000", "hash", "12345"));
        await Should.ThrowAsync<TelegramMethodRefusedException>(() => client.Account_GetPassword());
        script.Sent.ShouldBeEmpty();
    }

    [TestCase(TelegramConnectionPurpose.SignIn)]
    [TestCase(TelegramConnectionPurpose.Removal)]
    public async Task The_log_out_is_refused_outside_its_scope_and_allowed_inside_it(TelegramConnectionPurpose purpose)
    {
        var script = new TelegramScript().Answer<TL.Methods.Auth_LogOut>(_ => new Auth_LoggedOut());
        using var client = new ScriptedTelegramClient(script, purpose);

        await Should.ThrowAsync<TelegramMethodRefusedException>(() => client.Auth_LogOut());
        await client.InLogOutScopeAsync(() => client.Auth_LogOut());
        await Should.ThrowAsync<TelegramMethodRefusedException>(() => client.Auth_LogOut());

        script.Sent.Select(request => request.GetType().Name).ShouldBe(["Auth_LogOut"]);
    }

    [TestCase(TelegramConnectionPurpose.Pass)]
    [TestCase(TelegramConnectionPurpose.Test)]
    public async Task A_pass_or_a_test_never_logs_out_even_inside_the_scope(TelegramConnectionPurpose purpose)
    {
        var script = new TelegramScript().Answer<TL.Methods.Auth_LogOut>(_ => new Auth_LoggedOut());
        using var client = new ScriptedTelegramClient(script, purpose);

        await Should.ThrowAsync<TelegramMethodRefusedException>(() => client.InLogOutScopeAsync(() => client.Auth_LogOut()));

        script.Sent.ShouldBeEmpty();
    }

    [Test]
    public async Task The_log_out_scope_closes_when_the_call_inside_it_fails()
    {
        var script = new TelegramScript().Fail<TL.Methods.Auth_LogOut>(new InvalidOperationException("scripted failure"));
        using var client = new ScriptedTelegramClient(script, TelegramConnectionPurpose.Removal);

        await Should.ThrowAsync<InvalidOperationException>(() => client.InLogOutScopeAsync(() => client.Auth_LogOut()));
        await Should.ThrowAsync<TelegramMethodRefusedException>(() => client.Auth_LogOut());

        script.Sent.Count.ShouldBe(1);
    }

    [Test]
    public async Task A_wrapper_is_checked_by_what_it_carries()
    {
        var script = new TelegramScript().Answer<TL.Methods.InvokeWithLayer<Config>>(_ => new Config());
        using var client = new ScriptedTelegramClient(script, TelegramConnectionPurpose.Pass);
        var allowed = new TL.Methods.InvokeWithLayer<Config>
        {
            layer = 1,
            query = new TL.Methods.InitConnection<Config> { query = new TL.Methods.Help_GetConfig() },
        };
        var smuggled = new TL.Methods.InvokeWithoutUpdates<Messages_AffectedMessages>
        {
            query = new TL.Methods.Messages_ReadHistory(),
        };

        await client.Invoke(allowed);
        var refused = await Should.ThrowAsync<TelegramMethodRefusedException>(() => client.Invoke(smuggled));

        refused.RequestName.ShouldBe("Messages_ReadHistory");
        script.Sent.Count.ShouldBe(1);
    }

    [Test]
    public async Task A_null_request_is_refused()
    {
        var script = new TelegramScript();
        using var client = new ScriptedTelegramClient(script, TelegramConnectionPurpose.Pass);

        await Should.ThrowAsync<TelegramMethodRefusedException>(() => client.Invoke<Config>(null!));

        script.Sent.ShouldBeEmpty();
    }

    [Test]
    public void Every_purpose_allows_only_reads_and_the_protocol()
    {
        foreach (var purpose in Enum.GetValues<TelegramConnectionPurpose>())
        {
            TelegramMethodAllowList.AllowedFor(purpose)
                .Select(type => type.Name)
                .ShouldAllBe(name => !name.Contains("Send", StringComparison.Ordinal) || name == "Auth_SendCode");
        }
    }

    [Test]
    public void The_client_disables_updates_and_limits_retries_at_construction()
    {
        using var client = new ScriptedTelegramClient(new TelegramScript(), TelegramConnectionPurpose.Pass);

        WithoutUpdates(client).ShouldBeTrue();
        client.FloodRetryThreshold.ShouldBe(TelegramDefaults.FloodRetryThresholdSeconds);
        client.MaxAutoReconnects.ShouldBe(TelegramDefaults.MaxAutoReconnects);
    }

    [Test]
    public async Task Updates_are_disabled_again_on_a_new_data_centre_session_before_the_next_request_is_sent()
    {
        var disabledWhenSent = new List<bool>();
        var script = new TelegramScript();
        using var client = new ScriptedTelegramClient(script, TelegramConnectionPurpose.Test);
        script.Answer<TL.Methods.Users_GetUsers>(_ =>
        {
            disabledWhenSent.Add(WithoutUpdates(client));
            return Array.Empty<UserBase>();
        });
        var migrated = Activator.CreateInstance(DcSessionType())!;
        DcSession().SetValue(client, migrated);
        WithoutUpdates(client).ShouldBeFalse();

        await client.Users_GetUsers(InputUser.Self);

        disabledWhenSent.ShouldBe([true]);
        DcSession().GetValue(client).ShouldBeSameAs(migrated);
    }

    [Test]
    public async Task Connecting_disables_updates_and_reaches_only_the_socket_factory()
    {
        var calls = 0;
        using var client = new ReadOnlyTelegramClient(Config(), null, _ => { }, TelegramConnectionPurpose.Test);
        client.TcpHandler = (_, _) =>
        {
            calls++;
            throw new InvalidOperationException(NoSocket);
        };
        DcSession().SetValue(client, Activator.CreateInstance(DcSessionType())!);

        var thrown = await Should.ThrowAsync<InvalidOperationException>(() => client.ConnectReadOnlyAsync());

        thrown.Message.ShouldBe(NoSocket);
        calls.ShouldBeGreaterThan(0);
        WithoutUpdates(client).ShouldBeTrue();
    }

    [Test]
    public void Constructing_and_disposing_the_client_writes_no_file()
    {
        var before = SessionFiles();
        var saved = new List<byte[]>();

        foreach (var purpose in Enum.GetValues<TelegramConnectionPurpose>())
        {
            using var client = new ReadOnlyTelegramClient(Config(), null, saved.Add, purpose);
            client.TcpHandler = (_, _) => throw new InvalidOperationException(NoSocket);
        }

        SessionFiles().ShouldBe(before);
    }

    [Test]
    public void The_read_only_client_seals_the_invoke_override()
    {
        var invoke = typeof(ReadOnlyTelegramClient).GetMethod(nameof(Client.Invoke))!;

        invoke.DeclaringType.ShouldBe(typeof(ReadOnlyTelegramClient));
        invoke.IsFinal.ShouldBeTrue();
    }

    private static TelegramClientConfig Config() =>
        new(ScriptedTelegramClient.TestApiId, ScriptedTelegramClient.TestApiHash, ScriptedTelegramClient.TestAppVersion);

    private static Type DcSessionType() => DcSession().FieldType;

    private static FieldInfo DcSession() =>
        typeof(Client).GetField(DcSessionField, BindingFlags.NonPublic | BindingFlags.Instance)
        ?? throw new InvalidOperationException("The library no longer has the data-centre session field; re-check T0 result R11.");

    private static bool WithoutUpdates(Client client)
    {
        var session = DcSession().GetValue(client)!;
        var flag = session.GetType().GetField(WithoutUpdatesField, BindingFlags.NonPublic | BindingFlags.Instance)
            ?? throw new InvalidOperationException("The library no longer has the updates switch; re-check T0 result R11.");
        return (bool)flag.GetValue(session)!;
    }

    private static string[] SessionFiles() =>
        new[] { AppContext.BaseDirectory, Environment.CurrentDirectory, Path.GetDirectoryName(Client.DefaultConfig(SessionPathnameKey))! }
            .Distinct()
            .Where(Directory.Exists)
            .SelectMany(folder => Directory.EnumerateFiles(folder, SessionFileName, SearchOption.TopDirectoryOnly))
            .Order(StringComparer.Ordinal)
            .ToArray();
}
