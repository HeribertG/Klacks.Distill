// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Telegram;
using Klacks.Distill.Tests.Telegram;
using Shouldly;
using TL;
using WTelegram;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The allow-list against the whole library (owner decision 4, sentence S5): every request type of <c>TL.Methods</c> is answered per
/// purpose exactly as the table below says, so a library update that adds a method cannot widen the list silently; the write families
/// are refused by name pattern as a second, independent net; every wrapper type of the library is known; a wrapper is judged by what
/// it carries, to the innermost request; and every request the library sends by itself on the paths Distill uses is allowed. The one
/// request type outside <c>TL.Methods</c>, <c>TL.BoolMethod</c>, is a carrier the library's deserializer builds around a received
/// method (it is never sent) and is refused like everything not listed.
/// </summary>
[TestFixture]
public class TelegramMethodAllowListTests
{
    private const string RequestNamespace = "TL.Methods";
    private const string LogOut = "Auth_LogOut";

    private static readonly TelegramConnectionPurpose[] Every = Enum.GetValues<TelegramConnectionPurpose>();

    private static readonly Dictionary<string, TelegramConnectionPurpose[]> ExpectedAllowed = new(StringComparer.Ordinal)
    {
        ["InvokeWithLayer`1"] = Every,
        ["InitConnection`1"] = Every,
        ["InvokeWithoutUpdates`1"] = Every,
        ["Help_GetConfig"] = Every,
        ["Ping"] = Every,
        ["PingDelayDisconnect"] = Every,
        ["GetFutureSalts"] = Every,
        ["Updates_GetState"] = Every,
        ["Auth_SendCode"] = [TelegramConnectionPurpose.SignIn],
        ["Auth_ResendCode"] = [TelegramConnectionPurpose.SignIn],
        ["Auth_SignIn"] = [TelegramConnectionPurpose.SignIn],
        ["Account_GetPassword"] = [TelegramConnectionPurpose.SignIn],
        ["Auth_CheckPassword"] = [TelegramConnectionPurpose.SignIn],
        ["Users_GetUsers"] = [TelegramConnectionPurpose.SignIn, TelegramConnectionPurpose.Pass, TelegramConnectionPurpose.Test],
        ["Messages_GetDialogs"] = [TelegramConnectionPurpose.Pass],
        ["Messages_GetPinnedDialogs"] = [TelegramConnectionPurpose.Pass],
        ["Messages_GetHistory"] = [TelegramConnectionPurpose.Pass],
        ["Messages_Search"] = [TelegramConnectionPurpose.Pass],
    };

    private static readonly TelegramConnectionPurpose[] LogOutPurposes = [TelegramConnectionPurpose.SignIn, TelegramConnectionPurpose.Removal];

    private static readonly string[] AllowedWrappers = ["InvokeWithLayer`1", "InitConnection`1", "InvokeWithoutUpdates`1"];

    private static readonly string[] RefusedWrappers =
    [
        "InvokeAfterMsg`1", "InvokeAfterMsgs`1", "InvokeWithMessagesRange`1", "InvokeWithTakeout`1", "InvokeWithBusinessConnection`1",
        "InvokeWithGooglePlayIntegrity`1", "InvokeWithApnsSecret`1", "InvokeWithReCaptcha`1",
    ];

    private static readonly string[] BelowTheInterceptionPoint = ["ReqPqMulti", "ReqDHParams", "SetClientDHParams"];

    private static readonly Dictionary<string, string> RefusedFamilies = new(StringComparer.Ordinal)
    {
        ["send"] = "^Messages_Send|^Messages_Forward|^Messages_StartBot|^Phone_",
        ["read marking"] = "ReadHistory|^Messages_ReadMentions$|^Messages_ReadMessageContents$|^Channels_ReadMessageContents$|^Messages_ReadReactions$|^Messages_Read",
        ["receipts"] = "^Messages_ReceivedMessages$|^Messages_ReceivedQueue$|Received",
        ["status"] = "^Account_UpdateStatus$",
        ["typing"] = "^Messages_SetTyping$|Typing",
        ["views"] = "^Messages_GetMessagesViews$|Views",
        ["delete"] = "Delete",
        ["edit"] = "Edit",
        ["forward"] = "Forward",
        ["upload and download"] = "^Upload_|Upload|Download",
        ["contacts"] = "^Contacts_",
        ["account other than the password read"] = "^Account_(?!GetPassword$)",
        ["auth other than sign-in"] = "^Auth_(?!SendCode$|ResendCode$|SignIn$|CheckPassword$|LogOut$)",
        ["updates other than the state"] = "^Updates_(?!GetState$)",
        ["encrypted chats"] = "Encrypt",
        ["mark"] = "Mark",
        ["toggle"] = "Toggle",
        ["join and leave"] = "Join|Leave",
        ["save"] = "Save",
        ["report"] = "Report",
        ["block"] = "Block",
        ["accept"] = "Accept",
        ["install"] = "Install",
        ["set"] = "_Set",
        ["update"] = "_Update",
        ["create and invite"] = "Create|Invite",
        ["import"] = "Import",
        ["unread mentions"] = "^Messages_GetUnreadMentions$",
    };

    [Test]
    public void Every_request_type_of_the_library_is_answered_as_the_table_says_for_every_purpose()
    {
        var types = RequestTypes();
        var offenders = new List<string>();

        foreach (var type in types)
        {
            var query = Instance(type);
            ExpectedAllowed.TryGetValue(type.Name, out var allowedFor);
            foreach (var purpose in Every)
            {
                var expected = allowedFor?.Contains(purpose) == true;
                var expectedInScope = expected || (type.Name == LogOut && LogOutPurposes.Contains(purpose));
                if (TelegramMethodAllowList.IsAllowed(query, purpose, inLogOutScope: false) != expected)
                {
                    offenders.Add($"{type.Name} for {purpose} outside the log-out scope");
                }

                if (TelegramMethodAllowList.IsAllowed(query, purpose, inLogOutScope: true) != expectedInScope)
                {
                    offenders.Add($"{type.Name} for {purpose} inside the log-out scope");
                }
            }
        }

        var allowedCount = types.Count(type => Every.Any(purpose => TelegramMethodAllowList.IsAllowed(Instance(type), purpose, true)));
        TestContext.Out.WriteLine($"{types.Count} request types in {RequestNamespace}; {allowedCount} allowed for some purpose");
        types.Count.ShouldBeGreaterThan(ExpectedAllowed.Count);
        ExpectedAllowed.Keys.ShouldAllBe(name => types.Any(type => type.Name == name));
        offenders.ShouldBeEmpty();
    }

    [Test]
    public void Every_request_type_outside_the_methods_namespace_is_the_deserializers_carrier_and_is_refused()
    {
        var outside = typeof(Client).Assembly.GetTypes()
            .Where(type => type.Namespace != RequestNamespace && ImplementsMethod(type))
            .ToList();

        outside.ShouldBe([typeof(BoolMethod)]);
        var carrier = new BoolMethod { query = new TL.Methods.Help_GetConfig() };
        Every.ShouldAllBe(purpose => !TelegramMethodAllowList.IsAllowed(carrier, purpose, true));
    }

    [Test]
    public void The_allow_list_names_exactly_the_tables_requests()
    {
        foreach (var purpose in Every)
        {
            var expected = ExpectedAllowed.Where(entry => entry.Value.Contains(purpose) && !entry.Key.Contains('`', StringComparison.Ordinal))
                .Select(entry => entry.Key);

            TelegramMethodAllowList.AllowedFor(purpose).Select(type => type.Name).ShouldBe(expected, ignoreOrder: true);
        }

        TelegramMethodAllowList.Wrappers.Select(type => type.Name).ShouldBe(AllowedWrappers, ignoreOrder: true);
    }

    [Test]
    public void Every_write_family_is_refused_for_every_purpose_also_inside_the_log_out_scope()
    {
        var types = RequestTypes();
        var empty = new List<string>();
        var offenders = new List<string>();

        foreach (var (family, pattern) in RefusedFamilies)
        {
            var matches = types.Where(type => Regex.IsMatch(type.Name, pattern)).ToList();
            TestContext.Out.WriteLine($"{family} ({matches.Count}): {string.Join(", ", matches.Select(type => type.Name).Order(StringComparer.Ordinal))}");
            if (matches.Count == 0)
            {
                empty.Add(family);
            }

            offenders.AddRange(matches
                .Where(type => Every.Any(purpose => TelegramMethodAllowList.IsAllowed(Instance(type), purpose, inLogOutScope: true)))
                .Select(type => $"{family}: {type.Name}"));
        }

        empty.ShouldBeEmpty("A pattern that matches no request type would guard nothing.");
        offenders.ShouldBeEmpty();
    }

    [Test]
    public void Every_wrapper_type_of_the_library_is_known_to_the_allow_list()
    {
        var wrappers = RequestTypes()
            .Where(type => type.GetFields().Any(field => ImplementsMethod(field.FieldType) || IsMethodInterface(field.FieldType)))
            .Select(type => type.Name)
            .ToList();
        TestContext.Out.WriteLine($"Wrappers: {string.Join(", ", wrappers)}");

        wrappers.ShouldBe(AllowedWrappers.Concat(RefusedWrappers), ignoreOrder: true);
        TelegramMethodAllowList.Wrappers.ShouldAllBe(definition => AllowedWrappers.Contains(definition.Name));
    }

    [Test]
    public void A_known_but_refused_wrapper_is_refused_even_around_an_allowed_request()
    {
        foreach (var name in RefusedWrappers)
        {
            var wrapper = Instance(RequestTypes().Single(type => type.Name == name));

            TelegramMethodAllowList.IsAllowed(wrapper, TelegramConnectionPurpose.Pass, inLogOutScope: false).ShouldBeFalse(name);
        }
    }

    [Test]
    public void A_wrapper_nested_in_wrappers_is_unwrapped_to_the_innermost_request()
    {
        var allowed = Wrap(new TL.Methods.Help_GetConfig());
        var refused = Wrap(new TL.Methods.Messages_ReadHistory());
        var notForThePurpose = Wrap(new TL.Methods.Auth_SendCode());

        TelegramMethodAllowList.IsAllowed(allowed, TelegramConnectionPurpose.Removal, inLogOutScope: false).ShouldBeTrue();
        TelegramMethodAllowList.IsAllowed(refused, TelegramConnectionPurpose.Pass, inLogOutScope: true).ShouldBeFalse();
        TelegramMethodAllowList.RefusedRequestName(refused, TelegramConnectionPurpose.Pass, inLogOutScope: true).ShouldBe("Messages_ReadHistory");
        TelegramMethodAllowList.IsAllowed(notForThePurpose, TelegramConnectionPurpose.Pass, inLogOutScope: false).ShouldBeFalse();
        TelegramMethodAllowList.IsAllowed(notForThePurpose, TelegramConnectionPurpose.SignIn, inLogOutScope: false).ShouldBeTrue();
    }

    [Test]
    public void An_allowed_wrapper_around_a_refused_wrapper_is_refused()
    {
        var query = new TL.Methods.InvokeWithoutUpdates<Config>
        {
            query = new TL.Methods.InvokeWithTakeout<Config> { takeout_id = 1, query = new TL.Methods.Help_GetConfig() },
        };

        TelegramMethodAllowList.RefusedRequestName(query, TelegramConnectionPurpose.Pass, inLogOutScope: false).ShouldBe("InvokeWithTakeout");
    }

    [Test]
    public void A_wrapper_without_a_request_or_nested_too_deep_is_refused()
    {
        var empty = new TL.Methods.InvokeWithLayer<Config> { layer = 1 };
        var cycle = new TL.Methods.InvokeWithoutUpdates<Config>();
        cycle.query = cycle;

        TelegramMethodAllowList.IsAllowed(empty, TelegramConnectionPurpose.Pass, inLogOutScope: false).ShouldBeFalse();
        TelegramMethodAllowList.IsAllowed(cycle, TelegramConnectionPurpose.Pass, inLogOutScope: false).ShouldBeFalse();
        TelegramMethodAllowList.IsAllowed(null!, TelegramConnectionPurpose.Pass, inLogOutScope: false).ShouldBeFalse();
    }

    [Test]
    public void Every_request_the_library_sends_by_itself_on_distills_paths_is_allowed_for_every_purpose()
    {
        var library = typeof(Client).Assembly;
        var reachable = IlRequestScanner.Reachable(library, WTelegramSpikeTests.DistillEntryNodes(), WTelegramSpikeTests.DeserializerMethods);
        var entries = IlRequestScanner.RequestsConstructedIn(library, reachable)
            .Where(entry => !BelowTheInterceptionPoint.Contains(entry.RequestName))
            .ToList();
        var libraryOwn = entries.Where(entry => !WTelegramSpikeTests.DistillGeneratedHelpers.Contains(entry.ByMethod))
            .Select(entry => entry.RequestName)
            .Distinct()
            .ToList();
        var distillOwn = entries.Where(entry => WTelegramSpikeTests.DistillGeneratedHelpers.Contains(entry.ByMethod))
            .Select(entry => entry.RequestName)
            .Distinct()
            .ToList();
        TestContext.Out.WriteLine($"Library's own: {string.Join(", ", libraryOwn)}; Distill's: {string.Join(", ", distillOwn)}");

        libraryOwn.ShouldNotBeEmpty();
        libraryOwn.ShouldAllBe(name => Every.All(purpose => AllowedByName(name, purpose, false)));
        distillOwn.ShouldAllBe(name => Every.Any(purpose => AllowedByName(name, purpose, true)));
    }

    private static bool AllowedByName(string plainName, TelegramConnectionPurpose purpose, bool inLogOutScope)
    {
        var type = RequestTypes().Single(candidate => Plain(candidate.Name) == plainName);
        return TelegramMethodAllowList.IsAllowed(Instance(type), purpose, inLogOutScope);
    }

    private static TL.Methods.InvokeWithoutUpdates<T> Wrap<T>(IMethod<T> inner) =>
        new()
        {
            query = new TL.Methods.InvokeWithLayer<T>
            {
                layer = 1,
                query = new TL.Methods.InitConnection<T> { query = inner },
            },
        };

    private static List<Type> RequestTypes() =>
        typeof(Client).Assembly.GetTypes()
            .Where(type => type.Namespace == RequestNamespace && !type.IsNested && ImplementsMethod(type))
            .OrderBy(type => type.Name, StringComparer.Ordinal)
            .ToList();

    private static object Instance(Type type)
    {
        if (!type.IsGenericTypeDefinition)
        {
            return Activator.CreateInstance(type)!;
        }

        var closed = type.MakeGenericType(typeof(Config));
        var wrapper = Activator.CreateInstance(closed)!;
        closed.GetField("query")!.SetValue(wrapper, new TL.Methods.Help_GetConfig());
        return wrapper;
    }

    private static bool ImplementsMethod(Type type) =>
        type.GetInterfaces().Any(contract => contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(IMethod<>));

    private static bool IsMethodInterface(Type type) => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IMethod<>);

    private static string Plain(string name) => name.Split('`')[0];
}
