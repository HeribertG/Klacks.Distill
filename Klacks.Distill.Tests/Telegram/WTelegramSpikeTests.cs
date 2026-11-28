// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using Shouldly;
using TL;
using WTelegram;

namespace Klacks.Distill.Tests.Telegram;

/// <summary>
/// T0: proves, without any network connection, the WTelegramClient facts the Telegram source relies on (results R1 to R11 of the
/// plan). Every test prints what it found to the test output, so the facts file can be written from one run.
/// </summary>
[TestFixture]
public class WTelegramSpikeTests
{
    private const string PinnedVersion = "4.4.12";
    private const string ApiId = "12345";
    private const string ApiHash = "0123456789abcdef0123456789abcdef";
    private const string SessionFileName = "WTelegram.session";
    private const string SessionPathnameKey = "session_pathname";
    private const string PhoneNumber = "+41790000000";
    private const string PhoneCodeHash = "hash";
    private const string LoginCode = "12345";
    private const int PingId = 1;
    private const int PingDisconnectDelaySeconds = 75;
    private const string ConstructorName = ".ctor";
    private const string DcSessionTypeName = "WTelegram.Session+DCSession";
    private const string WithoutUpdatesField = "withoutUpdates";

    private static readonly string[] KnownConfigKeys =
    [
        "api_id", "api_hash", "session_key", "device_model", "system_version", "app_version", "lang_code", "system_lang_code",
        "lang_pack", "init_params", "server_address", "user_id", "session_pathname", "test_server",
    ];

    private static readonly string[] InteractiveKeys =
        ["phone_number", "verification_code", "email", "email_verification_code", "password", "first_name", "last_name"];

    private static readonly string[] AllowedByDistill =
    [
        "InvokeWithLayer", "InitConnection", "InvokeWithoutUpdates", "Help_GetConfig", "Ping", "PingDelayDisconnect",
        "GetFutureSalts", "Updates_GetState", "ReqPqMulti", "ReqDHParams", "SetClientDHParams", "DestroySession",
        "Messages_GetDialogs", "Messages_GetPinnedDialogs", "Messages_GetHistory", "Messages_Search", "Users_GetUsers",
        "Auth_SendCode", "Auth_ResendCode", "Auth_SignIn", "Account_GetPassword", "Auth_CheckPassword", "Auth_LogOut",
    ];

    private static readonly string[] HelpersDistillNeverCalls =
    [
        "Login", "LoginUserIfNeeded", "LoginPasswordNeeded", "LoginBotIfNeeded", "GetClientForDC", "ReadHistory", "OpenChat",
        "DownloadFileAsync", "DownloadProfilePhotoAsync", "UploadFileAsync", "SendMessageAsync", "SendMediaAsync", "SendAlbumAsync",
        "ForwardMessagesAsync", "Messages_GetAllDialogs", "Messages_GetAllChats", "Channels_GetAllParticipants", "DeleteMessages",
        "Contacts_ResolveUsername", "RunLoginAsync", "LoginWithQRCode", "CachedOrResolveUsername", "DeleteChat", "DeleteChatUser",
        "EditChatAdmin", "EditChatPhoto", "EditChatTitle", "AddChatUser", "LeaveChat", "AnalyzeInviteLink", "GetFullChat", "GetMessages",
        "GetMessageByLink", "GetInputChannel", "Channels_GetAdminLog", "Channels_GetAllForumTopics", "Messages_Search",
        "Messages_SearchGlobal", "InvokeAffected", "HttpMode",
    ];

    private static readonly string[] DistillClientEntryPoints =
    [
        ".ctor", "ConnectAsync", "Invoke", "DisableUpdates", "LoginAlreadyDone", "Dispose", "DisposeAsync", "InputCheckPassword",
        "set_TcpHandler", "set_MaxAutoReconnects", "set_FloodRetryThreshold", "set_PingInterval",
    ];

    internal static readonly string[] DistillGeneratedHelpers =
    [
        "Messages_GetDialogs", "Messages_GetPinnedDialogs", "Messages_GetHistory", "Messages_Search", "Users_GetUsers",
        "Auth_SendCode", "Auth_ResendCode", "Auth_SignIn", "Account_GetPassword", "Auth_CheckPassword", "Auth_LogOut",
    ];

    private static readonly Type[] DistillConstructedTlTypes =
    [
        typeof(InputPeerUser), typeof(InputPeerChat), typeof(InputPeerChannel), typeof(InputUserSelf), typeof(InputMessagesFilterMyMentions),
        typeof(CodeSettings),
    ];

    private static readonly string[] SocketTypeNames = ["System.Net.Sockets.TcpClient", "System.Net.Sockets.Socket"];

    private static readonly string[] HttpTypeNames = ["System.Net.Http.HttpClient", "System.Net.Http.SocketsHttpHandler", "System.Net.Http.HttpClientHandler"];

    private static readonly Type[] NeverConstructedTypes = [typeof(UpdateManager), typeof(SecretChats)];

    internal static readonly string[] DeserializerMethods = ["ReadTL"];

    private static readonly string[] BareHandshakeHelpers = ["ReqDHParams", "ReqPq", "ReqPqMulti", "SetClientDHParams"];

    private readonly List<string> _askedKeys = [];

    [SetUp]
    public void ForgetAskedKeys() => _askedKeys.Clear();

    private string? Config(string what)
    {
        _askedKeys.Add(what);
        return what switch
        {
            "api_id" => ApiId,
            "api_hash" => ApiHash,
            "device_model" => "Klacks Distill (read-only)",
            _ => null,
        };
    }

    [Test]
    public void R1_the_pinned_version_loads_on_this_runtime_and_architecture()
    {
        var assembly = typeof(Client).Assembly;
        var informational = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? string.Empty;

        TestContext.Out.WriteLine($"R1: {informational} on {RuntimeInformation.FrameworkDescription}, {RuntimeInformation.ProcessArchitecture}, {RuntimeInformation.RuntimeIdentifier}, built for {assembly.GetCustomAttribute<System.Runtime.Versioning.TargetFrameworkAttribute>()?.FrameworkName}");
        informational.ShouldStartWith(PinnedVersion);
        informational.ShouldNotContain("dev");
    }

    [Test]
    public void R2_the_byte_array_constructor_asks_only_known_keys_and_writes_no_file()
    {
        var saved = 0;
        var before = SessionFiles();

        using (var client = new Client(what => Config(what)!, null, _ => saved++))
        {
            client.ShouldNotBeNull();
        }

        TestContext.Out.WriteLine($"R2: asked {string.Join(", ", _askedKeys.Distinct())}; session saved {saved} times; default session path checked {Client.DefaultConfig(SessionPathnameKey)}");
        _askedKeys.ShouldNotContain(key => InteractiveKeys.Contains(key));
        _askedKeys.ShouldNotContain(SessionPathnameKey);
        _askedKeys.Where(key => !KnownConfigKeys.Contains(key)).ShouldBeEmpty();
        SessionFiles().ShouldBe(before);
    }

    [Test]
    public async Task R3_every_helper_distill_uses_reaches_the_virtual_invoke_with_its_request_type()
    {
        using var client = new RecordingTelegramClient(Config);

        await client.Messages_GetDialogs(limit: 100, folder_id: 0, exclude_pinned: true);
        await client.Messages_GetPinnedDialogs(0);
        await client.Messages_GetHistory(InputPeer.Self, offset_id: 10, add_offset: -50, limit: 50, min_id: 10);
        await client.Messages_Search(InputPeer.Self, string.Empty, new InputMessagesFilterMyMentions(), limit: 50, min_id: 10);
        await client.Users_GetUsers(InputUser.Self);
        await client.Auth_SendCode(PhoneNumber, int.Parse(ApiId, NumberStyles.Integer, CultureInfo.InvariantCulture), ApiHash, new CodeSettings());
        await client.Auth_ResendCode(PhoneNumber, PhoneCodeHash);
        await client.Auth_SignIn(PhoneNumber, PhoneCodeHash, LoginCode);
        await client.Account_GetPassword();
        await client.Auth_CheckPassword(new InputCheckPasswordSRP());
        await client.Auth_LogOut();
        await client.PingDelayDisconnect(PingId, PingDisconnectDelaySeconds);

        var names = client.Requests.Select(request => request.GetType()).ToList();
        TestContext.Out.WriteLine($"R3: {string.Join(", ", names.Select(type => type.FullName))}");
        names.ShouldAllBe(type => type.Namespace == "TL.Methods");
        names.Select(type => type.Name).ShouldBe(
        [
            "Messages_GetDialogs", "Messages_GetPinnedDialogs", "Messages_GetHistory", "Messages_Search", "Users_GetUsers",
            "Auth_SendCode", "Auth_ResendCode", "Auth_SignIn", "Account_GetPassword", "Auth_CheckPassword", "Auth_LogOut",
            "PingDelayDisconnect",
        ]);
        typeof(Client).GetMethod(nameof(Client.Invoke))!.IsVirtual.ShouldBeTrue();
        var dialogs = (TL.Methods.Messages_GetDialogs)client.Requests[0];
        dialogs.limit.ShouldBe(100);
        dialogs.folder_id.ShouldBe(0);
        dialogs.flags.HasFlag(TL.Methods.Messages_GetDialogs.Flags.exclude_pinned).ShouldBeTrue();
        dialogs.flags.HasFlag(TL.Methods.Messages_GetDialogs.Flags.has_folder_id).ShouldBeTrue();
    }

    [Test]
    public void R3_the_helper_signatures_are_recorded()
    {
        string[] helpers =
        [
            "Messages_GetDialogs", "Messages_GetPinnedDialogs", "Messages_GetHistory", "Messages_Search", "Users_GetUsers",
            "Auth_SendCode", "Auth_ResendCode", "Auth_SignIn", "Account_GetPassword", "Auth_CheckPassword", "Auth_LogOut",
        ];
        var methods = typeof(SchemaExtensions).GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Where(method => helpers.Contains(method.Name))
            .ToList();

        foreach (var method in methods.OrderBy(method => method.Name, StringComparer.Ordinal))
        {
            var parameters = method.GetParameters().Skip(1).Select(parameter => $"{parameter.ParameterType.Name} {parameter.Name}");
            TestContext.Out.WriteLine($"R3 signature: {method.ReturnType.GetGenericArguments().Single().Name} {method.Name}({string.Join(", ", parameters)})");
        }

        methods.Select(method => method.Name).Distinct().Count().ShouldBe(helpers.Length);
    }

    [Test]
    public void R3_every_generated_helper_sends_through_the_virtual_invoke_except_the_unencrypted_key_exchange()
    {
        var library = typeof(Client).Assembly;
        var invokers = IlRequestScanner.HelperInvokers(library);
        var helpers = IlRequestScanner.HelperNames(library);

        var bare = invokers.Where(entry => entry.RequestName == "InvokeBare").Select(entry => entry.ByMethod).Distinct().Order(StringComparer.Ordinal).ToList();
        var withoutInvoke = helpers.Where(helper => !invokers.Any(entry => entry.ByMethod == helper)).ToList();
        TestContext.Out.WriteLine($"R3 dispatch: {helpers.Count} helpers; through InvokeBare: {string.Join(", ", bare)}; through InvokeAffected: {invokers.Count(entry => entry.RequestName == "InvokeAffected")}; without any invoke: {string.Join(", ", withoutInvoke)}");

        bare.ShouldBe(BareHandshakeHelpers);
        withoutInvoke.ShouldBeEmpty();
        typeof(Client).GetMethod("InvokeAffected")!.IsVirtual.ShouldBeFalse();
        IlRequestScanner.Callers(library, "Invoke").ShouldContain("InvokeAffected");
    }

    [TestCase(typeof(TL.Methods.InvokeWithLayer<Config>))]
    [TestCase(typeof(TL.Methods.InitConnection<Config>))]
    [TestCase(typeof(TL.Methods.InvokeWithoutUpdates<Config>))]
    public void R4_a_wrapper_request_exposes_its_inner_request_in_a_field_named_query(Type wrapper)
    {
        var field = wrapper.GetField("query", BindingFlags.Public | BindingFlags.Instance);

        TestContext.Out.WriteLine($"R4: {wrapper.Name}: {field?.FieldType.Name ?? "no field 'query'"}");
        field.ShouldNotBeNull();
    }

    [Test]
    public void R5_the_tl_members_the_mapper_and_the_reader_use_exist()
    {
        var mention = new MessageEntityMentionName { user_id = 42, offset = 0, length = 4 };
        var message = new Message
        {
            id = 7,
            date = new DateTime(2026, 11, 27, 8, 0, 0, DateTimeKind.Utc),
            message = "text",
            from_id = new PeerUser { user_id = 43 },
            peer_id = new PeerChannel { channel_id = 44 },
            entities = [mention],
            reply_to = new MessageReplyHeader { reply_to_msg_id = 3 },
            media = new MessageMediaPhoto(),
            flags = Message.Flags.out_ | Message.Flags.mentioned,
        };
        var service = new MessageService { id = 8, peer_id = new PeerUser { user_id = 43 } };
        var bot = new User { id = 45, first_name = "Ada", last_name = "Bot", username = "adabot", flags = User.Flags.bot };
        var supergroup = new Channel { id = 44, title = "Team", flags = Channel.Flags.megagroup };
        var channel = new Channel { id = 46, title = "News", flags = Channel.Flags.broadcast };
        var group = new Chat { id = 47, title = "Family" };
        var dialog = new Dialog
        {
            peer = new PeerChannel { channel_id = 44 },
            top_message = 9,
            unread_mentions_count = 1,
            folder_id = 0,
            flags = Dialog.Flags.pinned,
        };
        var dialogs = new Messages_DialogsSlice
        {
            dialogs = [dialog],
            messages = [message],
            chats = new Dictionary<long, ChatBase> { [supergroup.id] = supergroup },
            users = new Dictionary<long, User> { [bot.id] = bot },
            count = 1,
        };
        var pinned = new Messages_PeerDialogs { dialogs = [dialog], messages = [message], chats = [], users = [] };
        var history = new Messages_Messages { messages = [message, service], chats = [], users = [] };

        message.flags.HasFlag(Message.Flags.out_).ShouldBeTrue();
        message.flags.HasFlag(Message.Flags.mentioned).ShouldBeTrue();
        message.From.ID.ShouldBe(43);
        message.Peer.ID.ShouldBe(44);
        message.ReplyTo.ShouldBeOfType<MessageReplyHeader>();
        message.entities.OfType<MessageEntityMentionName>().Single().user_id.ShouldBe(42);
        bot.IsBot.ShouldBeTrue();
        bot.MainUsername.ShouldBe("adabot");
        supergroup.IsGroup.ShouldBeTrue();
        supergroup.IsChannel.ShouldBeFalse();
        channel.IsChannel.ShouldBeTrue();
        group.ID.ShouldBe(47);
        group.IsGroup.ShouldBeTrue();
        service.id.ShouldBe(8);
        dialog.top_message.ShouldBe(9);
        dialog.Peer.ID.ShouldBe(44);
        dialog.TopMessage.ShouldBe(9);
        dialog.flags.HasFlag(Dialog.Flags.pinned).ShouldBeTrue();
        dialogs.Dialogs.Length.ShouldBe(1);
        dialogs.Messages.Length.ShouldBe(1);
        dialogs.users.ShouldContainKey(45);
        dialogs.chats.ShouldContainKey(44);
        pinned.dialogs.Length.ShouldBe(1);
        history.Messages.Length.ShouldBe(2);
        TestContext.Out.WriteLine("R5: all members compiled with the names of the plan");
    }

    [Test]
    public void R6_every_request_the_library_makes_by_itself_is_allowed_or_only_reachable_from_a_helper_distill_never_calls()
    {
        var library = typeof(Client).Assembly;
        var everything = IlRequestScanner.Requests(library);
        var inventory = everything.Where(entry => !DeserializerMethods.Contains(entry.ByMethod)).ToList();
        TestContext.Out.WriteLine($"R6: {everything.Count - inventory.Count} request constructions are in the deserializer {string.Join(", ", DeserializerMethods)} only (reading a received frame, never sending)");
        foreach (var entry in inventory)
        {
            TestContext.Out.WriteLine($"R6 inventory: {entry.RequestName} by {entry.ByMethod}");
        }

        var reachable = IlRequestScanner.Reachable(library, DistillEntryNodes(), DeserializerMethods);
        var reachableRequests = IlRequestScanner.RequestsConstructedIn(library, reachable);
        foreach (var entry in reachableRequests)
        {
            TestContext.Out.WriteLine($"R6 reachable from Distill's entry points: {entry.RequestName} by {entry.ByMethod}");
        }

        var unexplained = reachableRequests
            .Where(entry => !AllowedByDistill.Contains(entry.RequestName))
            .Select(entry => $"{entry.RequestName} by {entry.ByMethod}")
            .Distinct()
            .ToList();

        unexplained.ShouldBeEmpty("Each line is a request reachable from the calls Distill makes that is not on Distill's allow-list.");
        inventory.Where(entry => !AllowedByDistill.Contains(entry.RequestName))
            .ShouldAllBe(entry => !reachable.Contains(IlRequestScanner.Node(typeof(Client), entry.ByMethod)));
    }

    [Test]
    public void R6_the_helpers_distill_never_calls_are_not_called_by_the_library_from_any_other_method()
    {
        var library = typeof(Client).Assembly;
        var reachable = IlRequestScanner.Reachable(library, DistillEntryNodes(), DeserializerMethods);
        var reachableClientMethods = reachable
            .Where(node => node.StartsWith(typeof(Client).FullName + "::", StringComparison.Ordinal))
            .Select(IlRequestScanner.MethodPart)
            .Order(StringComparer.Ordinal)
            .ToList();
        TestContext.Out.WriteLine($"R6 reachable client methods: {string.Join(", ", reachableClientMethods)}");
        foreach (var helper in HelpersDistillNeverCalls)
        {
            foreach (var caller in IlRequestScanner.Callers(library, helper))
            {
                TestContext.Out.WriteLine($"R6 callers (all, reachable or not): {helper} is called by {caller}");
            }
        }

        var reachedNeverCalled = HelpersDistillNeverCalls.Where(reachableClientMethods.Contains).ToList();
        var reachedOtherTypes = reachable
            .Where(node => NeverConstructedTypes.Any(type => node.StartsWith(type.FullName + "::", StringComparison.Ordinal)))
            .ToList();

        reachedNeverCalled.ShouldBeEmpty(
            "A helper Distill never calls is reached from a method Distill calls (for example GetClientForDC, whose clones bypass the read-only override); stop and report.");
        reachedOtherTypes.ShouldBeEmpty("The update manager or the secret chats are reachable without Distill constructing them.");
    }

    [Test]
    public void R6_only_the_key_exchange_and_protocol_frames_bypass_the_virtual_invoke()
    {
        var library = typeof(Client).Assembly;
        var bareCallers = IlRequestScanner.Callers(library, "InvokeBare");
        var sendCallers = IlRequestScanner.Callers(library, "SendAsync");
        var clientConstructions = IlRequestScanner.ClientCreators(library)
            .Select(entry => entry.ByMethod)
            .Where(method => method != ConstructorName)
            .Distinct()
            .ToList();

        TestContext.Out.WriteLine($"R6 bypass: InvokeBare called by {string.Join(", ", bareCallers)}; SendAsync called by {string.Join(", ", sendCallers)}; a Client is constructed inside the library by {string.Join(", ", clientConstructions)}");
        bareCallers.ShouldBeEmpty();
        sendCallers.Order(StringComparer.Ordinal).ShouldBe(["HandleMessageAsync", "HttpWait", "Invoke", "InvokeBare", "ResetAsync"]);
        clientConstructions.ShouldBe(["GetClientForDC"]);
    }

    [Test]
    public async Task R7_the_socket_factory_is_the_only_way_to_the_network()
    {
        var calls = new List<string>();
        using var client = new Client(what => Config(what)!, null, _ => { });
        client.MaxAutoReconnects = 0;
        client.TcpHandler = (host, port) =>
        {
            calls.Add($"{host}:{port}");
            throw new InvalidOperationException("no network in the spike");
        };
        _askedKeys.Clear();

        var thrown = await Should.ThrowAsync<InvalidOperationException>(() => client.ConnectAsync());

        var creators = IlRequestScanner.SocketCreators(typeof(Client).Assembly);
        var httpCreators = IlRequestScanner.HttpCreators(typeof(Client).Assembly);
        TestContext.Out.WriteLine($"R7: handler called {calls.Count} times; connect asked {string.Join(", ", _askedKeys.Distinct())}; sockets created by {string.Join(", ", creators.Select(entry => entry.ByMethod))}; HTTP clients created by {string.Join(", ", httpCreators.Select(entry => entry.ByMethod))}");
        var reachable = IlRequestScanner.Reachable(typeof(Client).Assembly, DistillEntryNodes(), DeserializerMethods);
        var reachableHttp = IlRequestScanner.CreatorsIn(typeof(Client).Assembly, reachable, HttpTypeNames);
        var reachableSockets = IlRequestScanner.CreatorsIn(typeof(Client).Assembly, reachable, SocketTypeNames);
        TestContext.Out.WriteLine($"R7 reachable from Distill's entry points: sockets by {string.Join(", ", reachableSockets.Select(entry => entry.ByMethod))}; HTTP clients by {string.Join(", ", reachableHttp.Select(entry => entry.ByMethod))}");
        thrown.Message.ShouldBe("no network in the spike");
        calls.Count.ShouldBe(1);
        creators.Select(entry => entry.ByMethod).Distinct().ShouldBe(["DefaultTcpHandler"], ignoreOrder: true);
        httpCreators.Select(entry => entry.ByMethod).Distinct().ShouldBe(["HttpMode", "SendAlbumAsync"], ignoreOrder: true);
        reachableHttp.ShouldBeEmpty();
        reachableSockets.Select(entry => entry.ByMethod).Distinct().ShouldBe(["DefaultTcpHandler"]);
    }

    [Test]
    public void R8_the_explicit_sign_in_path_exists()
    {
        var loginAlreadyDone = typeof(Client).GetMethod("LoginAlreadyDone", BindingFlags.Public | BindingFlags.Instance);
        var srpHelper = typeof(Client).Assembly.GetTypes()
            .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.Static))
            .FirstOrDefault(method => method.ReturnType == typeof(Task<InputCheckPasswordSRP>));

        TestContext.Out.WriteLine($"R8: LoginAlreadyDone {(loginAlreadyDone is null ? "missing" : $"present ({loginAlreadyDone.ReturnType.Name} LoginAlreadyDone({loginAlreadyDone.GetParameters().Single().ParameterType.Name}))")}; SRP helper {srpHelper?.DeclaringType?.Name}.{srpHelper?.Name}({string.Join(", ", srpHelper?.GetParameters().Select(parameter => $"{parameter.ParameterType.Name} {parameter.Name}") ?? [])})");
        loginAlreadyDone.ShouldNotBeNull();
        loginAlreadyDone.GetParameters().Single().ParameterType.ShouldBe(typeof(Auth_AuthorizationBase));
        srpHelper.ShouldNotBeNull();
        typeof(Auth_SentCode).GetField("phone_code_hash").ShouldNotBeNull();
        typeof(Auth_SentCode).GetField("type").ShouldNotBeNull();
        typeof(Auth_SentCodeTypeApp).ShouldNotBeNull();
        typeof(Auth_SentCodeTypeSms).ShouldNotBeNull();
        typeof(Auth_SentCodeTypeSetUpEmailRequired).ShouldNotBeNull();
        typeof(Auth_AuthorizationSignUpRequired).ShouldNotBeNull();
    }

    [Test]
    public void R9_an_rpc_exception_carries_code_message_and_the_number_of_an_x_error()
    {
        var members = typeof(RpcException).GetMembers(BindingFlags.Public | BindingFlags.Instance)
            .Where(member => member is PropertyInfo { PropertyType.Name: "Int32" } or FieldInfo { FieldType.Name: "Int32" })
            .Select(member => $"{member.Name} ({member.MemberType})")
            .ToList();
        var exception = new RpcException(420, "FLOOD_WAIT_X", 30);

        TestContext.Out.WriteLine($"R9: int members {string.Join(", ", members)}; namespace {typeof(RpcException).Namespace}");
        members.ShouldContain("Code (Field)");
        members.ShouldContain("X (Field)");
        exception.Code.ShouldBe(420);
        exception.Message.ShouldBe("FLOOD_WAIT_X");
        exception.X.ShouldBe(30);
    }

    [Test]
    public void R10_the_library_log_is_a_settable_delegate()
    {
        var original = Helpers.Log;
        var levels = new List<int>();
        try
        {
            Helpers.Log = (level, _) => levels.Add(level);
            using var client = new Client(what => Config(what)!, null, _ => { });
            TestContext.Out.WriteLine($"R10: {levels.Count} lines captured at construction (levels {string.Join(", ", levels.Distinct())})");
        }
        finally
        {
            Helpers.Log = original;
        }

        typeof(Helpers).GetProperty(nameof(Helpers.Log))!.PropertyType.ShouldBe(typeof(Action<int, string>));
        typeof(Helpers).GetProperty(nameof(Helpers.Log))!.CanWrite.ShouldBeTrue();
        levels.ShouldNotBeEmpty();
    }

    [Test]
    public void R11_updates_can_be_disabled_before_the_first_connect()
    {
        using var client = new Client(what => Config(what)!, null, _ => { });

        Should.NotThrow(() => client.DisableUpdates());
        TestContext.Out.WriteLine("R11: DisableUpdates() before ConnectAsync did not throw");
    }

    [Test]
    public void R11_the_updates_switch_lives_on_the_data_centre_session_not_on_the_client()
    {
        var dcSession = typeof(Client).Assembly.GetType(DcSessionTypeName);
        var flag = dcSession?.GetField(WithoutUpdatesField, BindingFlags.NonPublic | BindingFlags.Instance);
        var clientFlag = typeof(Client).GetField(WithoutUpdatesField, BindingFlags.NonPublic | BindingFlags.Instance);

        TestContext.Out.WriteLine($"R11: {WithoutUpdatesField} is a field of {dcSession?.FullName}; the client has no own field of that name: {clientFlag is null}");
        flag.ShouldNotBeNull();
        flag.FieldType.ShouldBe(typeof(bool));
        clientFlag.ShouldBeNull();
    }

    internal static IEnumerable<string> DistillEntryNodes() =>
        DistillClientEntryPoints.Select(method => IlRequestScanner.Node(typeof(Client), method))
            .Concat(DistillGeneratedHelpers.Select(method => IlRequestScanner.Node(typeof(SchemaExtensions), method)))
            .Concat(DistillConstructedTlTypes.Select(type => IlRequestScanner.Node(type, ConstructorName)))
            .Append(IlRequestScanner.Node(typeof(Helpers), "set_Log"));

    private static string[] SessionFiles() =>
        new[] { AppContext.BaseDirectory, Environment.CurrentDirectory, Path.GetDirectoryName(Client.DefaultConfig(SessionPathnameKey))! }
            .Distinct()
            .Where(Directory.Exists)
            .SelectMany(folder => Directory.EnumerateFiles(folder, SessionFileName, SearchOption.TopDirectoryOnly))
            .Order(StringComparer.Ordinal)
            .ToArray();
}
