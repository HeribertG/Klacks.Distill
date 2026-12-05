// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.OwnerNotifications;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// The owner notification's single send path, pinned in the source and the compiled code (owner decision of 2026-12-02, D3 of the
/// plan). Source scans run over every API file with comments and XML documentation removed (string literals are kept, so a type name
/// spelled in a string still counts); each rule is proven by a deliberately bad sample.
/// <list type="bullet">
/// <item>The delivery method is named only by the channel interface, its one implementation and the dispatcher (three calls: the
/// scheduled message, the security alert and the owner's test message); its signature is exactly (text, cancellation) and the interface has no other
/// member.</item>
/// <item>The message text is created only by the templates: in the source the type name appears only in its own file, the templates,
/// the interface and the channel (so a target-typed <c>new(...)</c> elsewhere has nowhere to take its type from), no alias import of
/// it exists, and no delivery call gets a <c>new</c> argument; in the compiled code no method outside the templates holds a
/// <c>newobj</c> of its one, internal constructor, no method outside the templates returns it, and only the delivery method takes it.
/// Remaining gap: creation through reflection with a name built at run time (for example <c>"OwnerNotification" + "Text"</c>) or
/// <c>GetUninitializedObject</c>; neither leaves the type name or a <c>newobj</c> behind.</item>
/// <item>The paired chat is written only by the pairing confirmation handler, whose command carries no value at all.</item>
/// <item>The assistant and the pipeline name nothing of the slice that sends, writes settings or pairs; the read-only overview query
/// (<c>ListOpenOwnerNotificationsQuery</c>) stays allowed for the assistant's skill.</item>
/// </list>
/// </summary>
[TestFixture]
public partial class OwnerNotificationSendSiteGuardTests
{
    private const string ChannelInterfaceFile = "Application/Interfaces/IOwnerNotificationChannel.cs";
    private const string ChannelFile = "Infrastructure/OwnerNotifications/TelegramBotNotificationChannel.cs";
    private const string DispatcherFile = "Application/OwnerNotifications/OwnerNotificationDispatcher.cs";
    private const string TemplatesFile = "Application/OwnerNotifications/OwnerNotificationTemplates.cs";
    private const string TextFile = "Application/OwnerNotifications/OwnerNotificationText.cs";
    private const string SettingsInterfaceFile = "Application/Interfaces/IOwnerNotificationSettingsRepository.cs";
    private const string SettingsRepositoryFile = "Infrastructure/Repositories/OwnerNotificationSettingsRepository.cs";
    private const string ConfirmHandlerFile = "Application/Handlers/ConfirmBotPairingCommandHandler.cs";
    private const string ConfirmCommandName = "ConfirmBotPairingCommand";
    private const string AssistantFolder = "Application/Assistant/";
    private const string PipelineServicesFolder = "Application/Services/";
    private const string PollingServiceFile = "Infrastructure/Background/DistillPollingService.cs";
    private const string PipelineStarterFile = "Infrastructure/Background/PipelineBackgroundStarter.cs";
    private const string TestAssemblyName = "Klacks.Distill.Tests";
    private const string AllowedAssistantReference = "ListOpenOwnerNotificationsQuery";

    private const string DeliverMethod = "DeliverAsync";
    private const string TextType = "OwnerNotificationText";
    private const string PairedChatWriter = "SavePairedChatAsync";
    private const int DispatcherDeliveries = 3;
    private const int MinimumAssistantFiles = 40;
    private const int MinimumPipelineFiles = 80;

    private static readonly string[] SliceNamesForbiddenToAssistantAndPipeline =
    [
        "IOwnerNotificationChannel", "TelegramBotNotificationChannel", "OwnerNotificationDispatcher", "OwnerNotificationTemplates",
        "OwnerNotificationText", "OwnerNotificationTestGate", "IOwnerNotificationSettingsRepository", "OwnerNotificationSettingsRepository",
        "IBotPairingReader", "IPendingBotPairingStore", "OwnerNotificationDetector", "OwnerNotificationLedger",
        "IOwnerNotificationEventRepository", "IOwnerNotificationConditionSource", "OwnerNotificationService", "TelegramBotApiContract",
        "UpdateOwnerNotificationSettingsCommand", "UpdateOwnerNotificationLanguageCommand", "StartBotPairingCommand", "CheckBotPairingCommand", "ConfirmBotPairingCommand",
        "CancelBotPairingCommand", "RemoveBotRecipientCommand", "SendTestNotificationCommand", "DeliverAsync", "SavePairedChatAsync",
        "ISecurityAlertRepository", "SecurityAlertRepository", "SecurityAlertDetector",
    ];

    [Test]
    public void The_delivery_method_is_called_only_by_the_dispatcher()
    {
        DeliverOffenders(ApiSources()).ShouldBeEmpty(
            "Only OwnerNotificationDispatcher may deliver a notification (scheduled message and test message).");
    }

    [Test]
    public void The_delivery_guard_reports_a_new_caller_a_method_group_and_a_call_after_a_url()
    {
        var sources = KnownDeliverySites().Concat(new List<(string Path, string Source)>
        {
            ("Application/Assistant/Skills/SneakySkill.cs", "await channel.DeliverAsync(text, cancellationToken);"),
            ("Application/Handlers/SneakyHandler.cs", "Func<OwnerNotificationText, CancellationToken, Task<OwnerNotificationDelivery>> send = channel.DeliverAsync;"),
            ("Infrastructure/Other.cs", "var url = \"https://x.test/a\"; await channel.DeliverAsync(text, cancellationToken);"),
            ("Infrastructure/Commented.cs", "// await channel.DeliverAsync(text, cancellationToken);\n/* channel.DeliverAsync(text, token); */"),
            ("Infrastructure/Documented.cs", "/// <see cref=\"IOwnerNotificationChannel.DeliverAsync\"/>"),
        }).ToList();

        DeliverOffenders(sources).ShouldBe(
            ["Application/Assistant/Skills/SneakySkill.cs: 1", "Application/Handlers/SneakyHandler.cs: 1", "Infrastructure/Other.cs: 1"],
            ignoreOrder: true);
    }

    [Test]
    public void The_delivery_guard_reports_a_third_call_in_the_dispatcher()
    {
        var sources = KnownDeliverySites()
            .Select(site => site.Path == DispatcherFile ? (site.Path, site.Source + "\nawait channel.DeliverAsync(text, token);") : site)
            .ToList();

        DeliverOffenders(sources).ShouldBe([$"{DispatcherFile}: {DispatcherDeliveries + 1}"]);
    }

    [Test]
    public void The_channel_takes_only_the_text_and_a_cancellation_and_has_no_other_member()
    {
        var members = typeof(IOwnerNotificationChannel).GetMembers();
        members.Select(member => member.Name).ShouldBe([DeliverMethod]);

        var method = typeof(IOwnerNotificationChannel).GetMethod(DeliverMethod)!;
        method.GetParameters().Select(parameter => parameter.ParameterType).ShouldBe([typeof(OwnerNotificationText), typeof(CancellationToken)]);
        method.ReturnType.ShouldBe(typeof(Task<OwnerNotificationDelivery>));
    }

    [Test]
    public void The_text_is_constructed_only_by_the_templates_in_the_source()
    {
        TextOffenders(ApiSources()).ShouldBeEmpty(
            "OwnerNotificationText may be created and named only where the plan allows it; a target-typed new(...) needs the type name "
            + "nearby, which is why the name itself is pinned.");
    }

    [TestCase(DispatcherFile, "var text = new OwnerNotificationText(\"hello\");", "names the text")]
    [TestCase(ChannelFile, "var text = new OwnerNotificationText(\"hello\");", "new OwnerNotificationText(")]
    [TestCase(ChannelFile, "var text = new  global::Klacks.Distill.Api.Application.OwnerNotifications.OwnerNotificationText (\"x\");", "new OwnerNotificationText(")]
    [TestCase(ChannelFile, "OwnerNotificationText text = new(\"hello\");", "OwnerNotificationText declared with new(")]
    [TestCase(ChannelFile, "OwnerNotificationText? text = new (\"hello\");", "OwnerNotificationText declared with new(")]
    [TestCase(ChannelFile, "var url = \"https://x.test\"; OwnerNotificationText text = new(\"hello\");", "OwnerNotificationText declared with new(")]
    [TestCase(DispatcherFile, "OwnerNotificationText text = new(\"hello\");", "names the text")]
    [TestCase("Application/Assistant/Skills/SneakySkill.cs", "private static OwnerNotificationText Make() =>\n    new(\"hello\");", "names the text")]
    [TestCase("Application/Assistant/Skills/SneakySkill.cs", "Func<OwnerNotificationText> make = () => new(\"hello\");", "names the text")]
    [TestCase(DispatcherFile, "await channel.DeliverAsync(new(\"hello\"), cancellationToken);", "delivery with a new argument")]
    [TestCase(DispatcherFile, "await channel.DeliverAsync( new\n(\"hello\"), cancellationToken);", "delivery with a new argument")]
    [TestCase("Application/GlobalUsings.cs", "global using Line = Klacks.Distill.Api.Application.OwnerNotifications.OwnerNotificationText;", "names the text")]
    [TestCase(TemplatesFile, "using Line = Klacks.Distill.Api.Application.OwnerNotifications.OwnerNotificationText;", "alias import of OwnerNotificationText")]
    [TestCase("Infrastructure/Sneaky.cs", "var type = Type.GetType(\"Klacks.Distill.Api.Application.OwnerNotifications.OwnerNotificationText\");", "names the text")]
    [TestCase("Infrastructure/Sneaky.cs", "var instance = Activator.CreateInstance(typeof(OwnerNotificationText), true);", "names the text")]
    [TestCase(ChannelInterfaceFile, "Task<OwnerNotificationDelivery> DeliverAsync(OwnerNotificationText text, CancellationToken token);\nOwnerNotificationText Echo();", "names the text 2 times")]
    public void The_text_guard_reports_each_bad_sample(string path, string source, string expected)
    {
        var sources = KnownTextSites().Where(site => site.Path != path).Append((path, source)).ToList();

        TextOffenders(sources).ShouldContain(offender => offender.StartsWith(path + ": ", StringComparison.Ordinal) && offender.Contains(expected, StringComparison.Ordinal));
    }

    [Test]
    public void The_text_guard_accepts_the_allowed_shapes_and_ignores_comments()
    {
        var sources = KnownTextSites().Append(
            ("Application/OwnerNotifications/OwnerNotificationDispatcher.cs",
                "/// <see cref=\"OwnerNotificationText\"/> is built by the templates.\n// OwnerNotificationText text = new(\"x\");\n"
                + "var text = OwnerNotificationTemplates.Render(counts, language, link);\nvar options = new() { MaxDepth = 2 };")).ToList();

        TextOffenders(sources).ShouldBeEmpty();
    }

    [Test]
    public void The_text_has_one_internal_constructor_no_factory_and_no_conversion()
    {
        var type = typeof(OwnerNotificationText);
        var constructors = type.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        type.IsSealed.ShouldBeTrue();
        constructors.Length.ShouldBe(1);
        constructors[0].IsAssembly.ShouldBeTrue();
        type.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly).ShouldBeEmpty();
        type.Assembly.GetCustomAttributes<InternalsVisibleToAttribute>().Select(attribute => attribute.AssemblyName)
            .ShouldBe([TestAssemblyName], "Every assembly named here could call the internal constructor.");
    }

    [Test]
    public void No_compiled_api_code_outside_the_templates_creates_the_text()
    {
        var creators = ConstructorCallSites.MethodsCreating(TextConstructor(), typeof(OwnerNotificationText).Assembly.GetTypes());

        creators.ShouldNotBeEmpty("The IL walk must see the templates' own creation, or it sees nothing.");
        creators.Where(method => ConstructorCallSites.TopLevelType(method.DeclaringType!) != typeof(OwnerNotificationTemplates))
            .Select(method => $"{method.DeclaringType!.FullName}.{method.Name}")
            .ShouldBeEmpty();
    }

    [Test]
    public void The_compiled_code_walk_sees_a_target_typed_new_a_lambda_and_a_local_function()
    {
        var sampleTypes = typeof(TargetTypedTextSample).Assembly.GetTypes()
            .Where(type => type == typeof(TargetTypedTextSample) || IsNestedIn(type, typeof(TargetTypedTextSample)));

        var creators = ConstructorCallSites.MethodsCreating(TextConstructor(), sampleTypes);

        creators.Count.ShouldBe(3);
        TargetTypedTextSample.Local().Value.ShouldBe(TargetTypedTextSample.Sample);
    }

    [Test]
    public void No_api_method_outside_the_templates_returns_the_text_and_only_the_delivery_takes_it()
    {
        SignatureOffenders(typeof(OwnerNotificationText).Assembly.GetTypes()).ShouldBeEmpty();
    }

    [Test]
    public void The_signature_rule_reports_a_method_returning_the_text_and_one_taking_it()
    {
        var sampleTypes = typeof(TargetTypedTextSample).Assembly.GetTypes()
            .Where(type => type == typeof(TargetTypedTextSample) || IsNestedIn(type, typeof(TargetTypedTextSample)) || type == typeof(TextTakerSample));

        var offenders = SignatureOffenders(sampleTypes);

        offenders.ShouldContain(offender => offender.EndsWith($"{nameof(TargetTypedTextSample)}.{nameof(TargetTypedTextSample.Declared)}", StringComparison.Ordinal));
        offenders.ShouldContain(offender => offender.EndsWith($"{nameof(TargetTypedTextSample)}.{nameof(TargetTypedTextSample.Lambda)}", StringComparison.Ordinal));
        offenders.ShouldContain(offender => offender.EndsWith($"{nameof(TextTakerSample)}.{DeliverMethod}", StringComparison.Ordinal));
        SignatureOffenders([typeof(OwnerNotificationTemplates), typeof(IOwnerNotificationChannel)]).ShouldBeEmpty();
    }

    [Test]
    public void The_paired_chat_is_written_only_by_the_pairing_confirmation()
    {
        PairedChatOffenders(ApiSources()).ShouldBeEmpty();
    }

    [Test]
    public void The_paired_chat_guard_reports_another_writer()
    {
        var sources = new List<(string Path, string Source)>
        {
            (SettingsInterfaceFile, "Task SavePairedChatAsync(long chatId, DateTime pairedUtc, CancellationToken cancellationToken);"),
            (SettingsRepositoryFile, "public async Task SavePairedChatAsync(long chatId, DateTime pairedUtc, CancellationToken cancellationToken)"),
            (ConfirmHandlerFile, "await settings.SavePairedChatAsync(candidate.ChatId, candidate.ReceivedUtc, cancellationToken);"),
            ("Application/Handlers/UpdateOwnerNotificationSettingsCommandHandler.cs", "await settings.SavePairedChatAsync(request.ChatId, now, token);"),
            ("Application/Assistant/Skills/SneakySkill.cs", "// settings.SavePairedChatAsync(1, now, token);"),
        };

        PairedChatOffenders(sources).ShouldBe(["Application/Handlers/UpdateOwnerNotificationSettingsCommandHandler.cs"]);
    }

    [Test]
    public void The_pairing_confirmation_command_carries_no_value()
    {
        var command = typeof(OwnerNotificationText).Assembly.GetTypes().SingleOrDefault(type => type.Name == ConfirmCommandName);
        if (File.Exists(Path.Combine(RepositoryPaths.ApiRoot(), ConfirmHandlerFile)))
        {
            command.ShouldNotBeNull("The confirmation handler exists, so its command must exist as well.");
        }

        if (command is not null)
        {
            CarriesValue(command).ShouldBeFalse("The chat id must come from the server's own pairing candidate, never from the client (only the device the server read itself may ride along).");
        }
    }

    [TestCase(typeof(EmptyCommandSample), false)]
    [TestCase(typeof(ChatIdCommandSample), true)]
    [TestCase(typeof(PropertyCommandSample), true)]
    [TestCase(typeof(ConstructorCommandSample), true)]
    public void The_command_rule_sees_a_parameter_or_a_property(Type sample, bool carries)
    {
        CarriesValue(sample).ShouldBe(carries);
    }

    [Test]
    public void The_assistant_and_the_pipeline_name_nothing_of_the_send_slice()
    {
        var scanned = ApiSources().Where(site => IsAssistantOrPipeline(site.Path)).ToList();

        scanned.Count(site => site.Path.StartsWith(AssistantFolder, StringComparison.Ordinal)).ShouldBeGreaterThanOrEqualTo(MinimumAssistantFiles);
        scanned.Count(site => site.Path.StartsWith(PipelineServicesFolder, StringComparison.Ordinal)).ShouldBeGreaterThanOrEqualTo(MinimumPipelineFiles);
        scanned.Select(site => site.Path).ShouldContain(PollingServiceFile);
        scanned.Select(site => site.Path).ShouldContain(PipelineStarterFile);
        SliceOffenders(scanned).ShouldBeEmpty();
    }

    [Test]
    public void The_slice_guard_reports_a_sending_skill_and_allows_the_overview_query()
    {
        var sources = new List<(string Path, string Source)>
        {
            ("Application/Assistant/Skills/ListOwnerNotificationsSkill.cs",
                "var overview = await mediator.Send(new ListOpenOwnerNotificationsQuery(), token);\n"
                + "OwnerNotificationOverview result = overview; var state = OwnerNotificationChannelState.Ready;\n"
                + "var hours = OwnerNotificationRules.FetchFailureHours; var kind = OwnerNotificationKind.DeadlineSoon;\n"
                + "/// <see cref=\"OwnerNotificationDispatcher\"/> sends, this skill does not.\n// IOwnerNotificationChannel is not used here."),
            ("Application/Assistant/Skills/SendingSkill.cs", "await mediator.Send(new SendTestNotificationCommand(), token);"),
            ("Application/Assistant/AssistantToolRunner.cs", "private readonly IOwnerNotificationChannel _channel;"),
            ("Application/Services/DistillPipeline.cs", "await dispatcher.DispatchAsync(token); // OwnerNotificationDispatcher dispatcher"),
            ("Application/Services/DistillPipelineX.cs", "OwnerNotificationDispatcher dispatcher"),
            (PollingServiceFile, "services.GetRequiredService<IBotPairingReader>();"),
            (PipelineStarterFile, "var url = \"https://x\"; settings.SavePairedChatAsync(1, now, token);"),
        };

        SliceOffenders(sources).ShouldBe(
        [
            "Application/Assistant/Skills/SendingSkill.cs: SendTestNotificationCommand",
            "Application/Assistant/AssistantToolRunner.cs: IOwnerNotificationChannel",
            "Application/Services/DistillPipelineX.cs: OwnerNotificationDispatcher",
            $"{PollingServiceFile}: IBotPairingReader",
            $"{PipelineStarterFile}: SavePairedChatAsync",
        ], ignoreOrder: true);
        SliceNamesForbiddenToAssistantAndPipeline.ShouldNotContain(AllowedAssistantReference);
    }

    [Test]
    public void Comments_are_removed_but_strings_are_kept()
    {
        WithoutComments("var u = \"https://x\"; Call(); // DeliverAsync\n/* OwnerNotificationText */ var s = \"a // b\";")
            .ShouldBe("var u = \"https://x\"; Call(); \n var s = \"a // b\";");
        WithoutComments("var s = @\"C:\\\\\"; /// <see cref=\"X\"/>\nvar r = \"\"\"\n // kept\n \"\"\";")
            .ShouldBe("var s = @\"C:\\\\\"; \nvar r = \"\"\"\n // kept\n \"\"\";");
    }

    private static IReadOnlyList<string> DeliverOffenders(IEnumerable<(string Path, string Source)> sources)
    {
        var expected = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            [ChannelInterfaceFile] = 1,
            [ChannelFile] = 1,
            [DispatcherFile] = DispatcherDeliveries,
        };

        return sources
            .Select(site => (site.Path, Count: Identifier(DeliverMethod).Matches(WithoutComments(site.Source)).Count))
            .Where(site => site.Count > 0 && (!expected.TryGetValue(site.Path, out var allowed) || allowed != site.Count))
            .Select(site => $"{site.Path}: {site.Count}")
            .ToList();
    }

    private static IReadOnlyList<string> TextOffenders(IEnumerable<(string Path, string Source)> sources)
    {
        var namedAtMostOnce = new HashSet<string>(StringComparer.Ordinal) { ChannelInterfaceFile, ChannelFile };
        var namedFreely = new HashSet<string>(StringComparer.Ordinal) { TextFile, TemplatesFile };
        var offenders = new List<string>();
        foreach (var (path, source) in sources)
        {
            var code = WithoutComments(source);
            var names = Identifier(TextType).Matches(code).Count;
            if (names > 0 && !namedFreely.Contains(path) && !(namedAtMostOnce.Contains(path) && names == 1))
            {
                offenders.Add($"{path}: names the text {names} times");
            }

            if (ExplicitTextConstruction().IsMatch(code) && path != TemplatesFile)
            {
                offenders.Add($"{path}: new {TextType}(");
            }

            if (TargetTypedTextDeclaration().IsMatch(code) && path != TemplatesFile)
            {
                offenders.Add($"{path}: {TextType} declared with new(");
            }

            if (DeliveryWithNewArgument().IsMatch(code))
            {
                offenders.Add($"{path}: delivery with a new argument");
            }

            if (TextAliasImport().IsMatch(code))
            {
                offenders.Add($"{path}: alias import of {TextType}");
            }
        }

        return offenders;
    }

    private static IReadOnlyList<string> PairedChatOffenders(IEnumerable<(string Path, string Source)> sources)
    {
        var allowed = new HashSet<string>(StringComparer.Ordinal) { SettingsInterfaceFile, SettingsRepositoryFile, ConfirmHandlerFile };
        return sources
            .Where(site => !allowed.Contains(site.Path) && Identifier(PairedChatWriter).IsMatch(WithoutComments(site.Source)))
            .Select(site => site.Path)
            .ToList();
    }

    private static IReadOnlyList<string> SliceOffenders(IEnumerable<(string Path, string Source)> sources) =>
        sources
            .Where(site => IsAssistantOrPipeline(site.Path))
            .SelectMany(site => SliceNamesForbiddenToAssistantAndPipeline
                .Where(name => Identifier(name).IsMatch(WithoutComments(site.Source)))
                .Select(name => $"{site.Path}: {name}"))
            .ToList();

    private static bool IsAssistantOrPipeline(string path) =>
        path.StartsWith(AssistantFolder, StringComparison.Ordinal)
        || path.StartsWith(PipelineServicesFolder, StringComparison.Ordinal)
        || path == PollingServiceFile
        || path == PipelineStarterFile;

    private static bool CarriesValue(Type command) =>
        command.GetConstructors().Any(constructor => constructor.GetParameters().Any(parameter => !IsServerReadDevice(parameter.ParameterType)))
        || command.GetProperties(BindingFlags.Instance | BindingFlags.Public).Any(property => !IsServerReadDevice(property.PropertyType))
        || command.GetFields(BindingFlags.Instance | BindingFlags.Public).Length > 0;

    private static bool IsServerReadDevice(Type type) =>
        type == typeof(SignInDevice)
        && type.GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Select(property => (property.Name, property.PropertyType))
            .OrderBy(property => property.Name, StringComparer.Ordinal)
            .SequenceEqual(
            [
                (nameof(SignInDevice.Browser), typeof(DeviceBrowser)),
                (nameof(SignInDevice.Ip), typeof(string)),
                (nameof(SignInDevice.Platform), typeof(DevicePlatform)),
            ]);

    private static IReadOnlyList<string> SignatureOffenders(IEnumerable<Type> types)
    {
        var methods = types
            .SelectMany(type => type.GetMethods(
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
            .ToList();

        var returning = methods.Where(method => MentionsText(method.ReturnType)
            && ConstructorCallSites.TopLevelType(method.DeclaringType!) != typeof(OwnerNotificationTemplates));
        var taking = methods.Where(method => method.GetParameters().Any(parameter => MentionsText(parameter.ParameterType))
            && (method.Name != DeliverMethod || !typeof(IOwnerNotificationChannel).IsAssignableFrom(method.DeclaringType)));

        return returning.Concat(taking).Select(method => $"{method.DeclaringType!.FullName}.{method.Name}").Distinct().ToList();
    }

    private static bool MentionsText(Type type) =>
        type == typeof(OwnerNotificationText)
        || (type.HasElementType && MentionsText(type.GetElementType()!))
        || (type.IsGenericType && type.GetGenericArguments().Any(MentionsText));

    private static bool IsNestedIn(Type type, Type outer) =>
        type.DeclaringType is { } declaring && (declaring == outer || IsNestedIn(declaring, outer));

    private static ConstructorInfo TextConstructor() =>
        typeof(OwnerNotificationText).GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic).Single();

    private static List<(string Path, string Source)> ApiSources() =>
        RepositoryPaths.ApiSourceFiles()
            .Select(path => (RepositoryPaths.Relative(path).Replace('\\', '/'), File.ReadAllText(path)))
            .ToList();

    private static List<(string Path, string Source)> KnownDeliverySites() =>
    [
        (ChannelInterfaceFile, "Task<OwnerNotificationDelivery> DeliverAsync(OwnerNotificationText text, CancellationToken cancellationToken);"),
        (ChannelFile, "public async Task<OwnerNotificationDelivery> DeliverAsync(OwnerNotificationText text, CancellationToken cancellationToken)"),
        (DispatcherFile, "await channel.DeliverAsync(text, token);\nawait channel.DeliverAsync(OwnerNotificationTemplates.RenderTest(language, link), token);\nawait channel.DeliverAsync(text, cancellationToken);"),
    ];

    private static List<(string Path, string Source)> KnownTextSites() =>
    [
        (TextFile, "public sealed class OwnerNotificationText\n{\n    internal OwnerNotificationText(string value) => Value = value;\n    public override string ToString() => nameof(OwnerNotificationText);\n}"),
        (TemplatesFile, "public static OwnerNotificationText RenderTest(string language, string? link) => Text(lines);\nprivate static OwnerNotificationText Text(List<string> lines) =>\n    new OwnerNotificationText(string.Join(\"\\n\", lines));"),
        (ChannelInterfaceFile, "Task<OwnerNotificationDelivery> DeliverAsync(OwnerNotificationText text, CancellationToken cancellationToken);"),
        (ChannelFile, "private static readonly JsonSerializerOptions JsonOptions = new() { MaxDepth = 16 };\npublic async Task<OwnerNotificationDelivery> DeliverAsync(OwnerNotificationText text, CancellationToken cancellationToken)"),
    ];

    private static string WithoutComments(string source) =>
        CodeOrComment().Replace(source, match => match.Groups["comment"].Success ? string.Empty : match.Value);

    private static Regex Identifier(string name) => new($@"(?<![\w]){Regex.Escape(name)}(?![\w])");

    [GeneratedRegex("""
        (?<raw>"{3,}[\s\S]*?"{3,})
        |(?<verbatim>(?:\$@|@\$|@)"(?:[^"]|"")*")
        |(?<string>"(?:[^"\\\n]|\\.)*")
        |(?<char>'(?:[^'\\\n]|\\.)')
        |(?<comment>//[^\n]*|/\*[\s\S]*?\*/)
        """, RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex CodeOrComment();

    [GeneratedRegex(@"\bnew\s+(?:global::)?(?:[\w.]+\.)?OwnerNotificationText\s*\(")]
    private static partial Regex ExplicitTextConstruction();

    [GeneratedRegex(@"\bOwnerNotificationText\s*\??\s+\w+\s*(?:=|=>)\s*new\s*\(")]
    private static partial Regex TargetTypedTextDeclaration();

    [GeneratedRegex(@"\bDeliverAsync\s*\(\s*new\b")]
    private static partial Regex DeliveryWithNewArgument();

    [GeneratedRegex(@"\busing\s+\w+\s*=\s*(?:global::)?(?:[\w.]+\.)?OwnerNotificationText\s*;")]
    private static partial Regex TextAliasImport();

    private static class TargetTypedTextSample
    {
        internal const string Sample = "sample";

        internal static OwnerNotificationText Declared()
        {
            OwnerNotificationText text = new(Sample);
            return text;
        }

        internal static Func<OwnerNotificationText> Lambda() => () => new(Sample);

        internal static OwnerNotificationText Local()
        {
            return Make();

            static OwnerNotificationText Make() => new(Sample);
        }
    }

    private sealed class TextTakerSample
    {
        public Task<OwnerNotificationDelivery> DeliverAsync(OwnerNotificationText text, CancellationToken cancellationToken) =>
            Task.FromResult(new OwnerNotificationDelivery(default, text.Value.Length));
    }

    private sealed record EmptyCommandSample;

    private sealed record ChatIdCommandSample(long ChatId);

    private sealed class PropertyCommandSample
    {
        public long ChatId { get; init; }
    }

    private sealed class ConstructorCommandSample(long chatId)
    {
        private readonly long _chatId = chatId;

        public long Read() => _chatId;
    }
}
