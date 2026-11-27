// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using System.Reflection.Emit;

namespace Klacks.Distill.Tests.Telegram;

/// <summary>
/// Reads the IL of every method of the WTelegramClient assembly (offline, by reflection) and lists which MTProto request types the
/// library itself constructs (<c>newobj</c> of a <c>TL.Methods</c> type) or asks for through a generated helper (a call to a method of
/// <c>TL.SchemaExtensions</c> or <c>TL.MTProtoExtensions</c>) outside the generated helpers, which client method each generated helper
/// sends through, and which methods construct a <c>TcpClient</c>, a <c>Socket</c> or an <c>HttpClient</c>. <see cref="Reachable"/> walks
/// the call graph (direct calls, constructor calls, delegate creations and every library override of a called virtual member) from
/// given entry points; a node is an owner type plus a method name, compiler-generated state machines and lambdas folded into it.
/// </summary>
internal static class IlRequestScanner
{
    private const string RequestNamespace = "TL.Methods";
    private const string ClientType = "WTelegram.Client";
    private const char GenericArity = '`';
    private const char NameOpen = '<';
    private const char NameClose = '>';
    private const string NodeSeparator = "::";
    private const byte TwoByteOpCodePrefix = 0xFE;
    private const int TwoByteOpCodeBase = 0xFE00;
    private const int TokenSize = 4;
    private const int SwitchTargetSize = 4;
    private const BindingFlags AllMembers =
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    private static readonly string[] HelperClasses = ["TL.SchemaExtensions", "TL.MTProtoExtensions"];

    private static readonly string[] InvokePaths = ["Invoke", "InvokeAffected", "InvokeBare"];

    private static readonly Dictionary<short, OpCode> OpCodesByValue = typeof(OpCodes)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Select(field => (OpCode)field.GetValue(null)!)
        .ToDictionary(code => code.Value);

    private static readonly string[] SocketTypes = ["System.Net.Sockets.TcpClient", "System.Net.Sockets.Socket"];

    private static readonly string[] HttpTypes = ["System.Net.Http.HttpClient", "System.Net.Http.SocketsHttpHandler", "System.Net.Http.HttpClientHandler"];

    internal static IReadOnlyList<IlInventoryEntry> Requests(Assembly library) =>
        Scan(library, includeHelpers: false, member => member switch
        {
            ConstructorInfo constructor when constructor.DeclaringType?.Namespace == RequestNamespace => Plain(constructor.DeclaringType),
            MethodInfo method when HelperClasses.Contains(method.DeclaringType?.FullName) => method.Name,
            _ => null,
        });

    internal static IReadOnlyList<string> Callers(Assembly library, string methodName) =>
        Scan(library, includeHelpers: false, member => member is MethodBase method && method.Name == methodName
                && method.DeclaringType?.Assembly == library ? methodName : null)
            .Select(entry => entry.ByMethod)
            .Where(caller => caller != methodName)
            .Distinct()
            .ToList();

    internal static IReadOnlyList<IlInventoryEntry> HelperInvokers(Assembly library) =>
        Scan(library, includeHelpers: true, member => member is MethodInfo method && method.DeclaringType?.FullName == ClientType
                && InvokePaths.Contains(method.Name) ? method.Name : null)
            .Where(entry => HelperMethodNames(library).Contains(entry.ByMethod))
            .ToList();

    internal static IReadOnlyList<string> HelperNames(Assembly library) => HelperMethodNames(library).Order(StringComparer.Ordinal).ToList();

    internal static IReadOnlyList<IlInventoryEntry> SocketCreators(Assembly library) => Creators(library, SocketTypes);

    internal static IReadOnlyList<IlInventoryEntry> HttpCreators(Assembly library) => Creators(library, HttpTypes);

    internal static IReadOnlyList<IlInventoryEntry> ClientCreators(Assembly library) => Creators(library, [ClientType]);

    internal static IReadOnlySet<string> Reachable(Assembly library, IEnumerable<string> entryNodes, IReadOnlyCollection<string> notTraversed)
    {
        var methodsByNode = library.GetTypes()
            .SelectMany(type => type.GetMethods(AllMembers).Cast<MethodBase>().Concat(type.GetConstructors(AllMembers)))
            .GroupBy(NodeOf, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);
        var overridesByName = library.GetTypes()
            .SelectMany(type => type.GetMethods(AllMembers))
            .Where(method => method.IsVirtual)
            .GroupBy(method => method.Name, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);

        var reached = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Queue<string>(entryNodes);
        while (pending.TryDequeue(out var node))
        {
            if (!reached.Add(node) || notTraversed.Contains(MethodPart(node)) || !methodsByNode.TryGetValue(node, out var methods))
            {
                continue;
            }

            foreach (var target in methods.SelectMany(ReferencedMembers).OfType<MethodBase>().Where(target => target.DeclaringType?.Assembly == library))
            {
                pending.Enqueue(NodeOf(target));
                if (target.IsVirtual && !target.IsFinal && overridesByName.TryGetValue(target.Name, out var implementations))
                {
                    foreach (var implementation in implementations.Where(implementation => Extends(implementation.DeclaringType!, target.DeclaringType!)))
                    {
                        pending.Enqueue(NodeOf(implementation));
                    }
                }
            }
        }

        return reached;
    }

    internal static IReadOnlyList<IlInventoryEntry> RequestsConstructedIn(Assembly library, IReadOnlySet<string> nodes) =>
        Scan(library, includeHelpers: true, member => member is ConstructorInfo constructor && constructor.DeclaringType?.Namespace == RequestNamespace
                ? Plain(constructor.DeclaringType)
                : null, nodes);

    internal static IReadOnlyList<IlInventoryEntry> CreatorsIn(Assembly library, IReadOnlySet<string> nodes, params string[] typeNames) =>
        Scan(library, includeHelpers: true, member => member is ConstructorInfo constructor && typeNames.Contains(constructor.DeclaringType?.FullName)
            ? constructor.DeclaringType!.FullName
            : null, nodes);

    internal static string Node(Type owner, string method) => $"{owner.FullName}{NodeSeparator}{method}";

    internal static string MethodPart(string node) => node[(node.IndexOf(NodeSeparator, StringComparison.Ordinal) + NodeSeparator.Length)..];

    private static bool Extends(Type candidate, Type baseType)
    {
        var wanted = Definition(baseType);
        for (var type = candidate; type is not null; type = type.BaseType)
        {
            if (Definition(type) == wanted)
            {
                return true;
            }
        }

        return candidate.GetInterfaces().Any(contract => Definition(contract) == wanted);
    }

    private static Type Definition(Type type) => type.IsGenericType ? type.GetGenericTypeDefinition() : type;

    private static string NodeOf(MethodBase method)
    {
        var owner = method.DeclaringType!;
        while (owner.DeclaringType is not null && owner.Name.StartsWith(NameOpen))
        {
            owner = owner.DeclaringType;
        }

        if (owner.IsGenericType && !owner.IsGenericTypeDefinition)
        {
            owner = owner.GetGenericTypeDefinition();
        }

        return Node(owner, OuterName(method));
    }

    private static List<IlInventoryEntry> Creators(Assembly library, string[] typeNames) =>
        Scan(library, includeHelpers: false, member => member is ConstructorInfo constructor && typeNames.Contains(constructor.DeclaringType?.FullName)
            ? constructor.DeclaringType!.FullName
            : null);

    private static HashSet<string> HelperMethodNames(Assembly library) =>
        library.GetTypes()
            .Where(type => HelperClasses.Contains(type.FullName))
            .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
            .Select(method => method.Name)
            .ToHashSet(StringComparer.Ordinal);

    private static List<IlInventoryEntry> Scan(Assembly library, bool includeHelpers, Func<MemberInfo, string?> pick, IReadOnlySet<string>? onlyNodes = null)
    {
        var found = new HashSet<IlInventoryEntry>();
        foreach (var type in library.GetTypes().Where(type => includeHelpers || !IsHelperType(type)))
        {
            foreach (var method in type.GetMethods(AllMembers).Cast<MethodBase>().Concat(type.GetConstructors(AllMembers))
                .Where(method => onlyNodes is null || onlyNodes.Contains(NodeOf(method))))
            {
                foreach (var member in ReferencedMembers(method))
                {
                    if (pick(member) is { } name)
                    {
                        found.Add(new IlInventoryEntry(name, OuterName(method)));
                    }
                }
            }
        }

        return found.OrderBy(entry => entry.RequestName, StringComparer.Ordinal).ThenBy(entry => entry.ByMethod, StringComparer.Ordinal).ToList();
    }

    private static bool IsHelperType(Type type)
    {
        for (var current = type; current is not null; current = current.DeclaringType)
        {
            if (HelperClasses.Contains(current.FullName))
            {
                return true;
            }
        }

        return false;
    }

    private static IEnumerable<MemberInfo> ReferencedMembers(MethodBase method)
    {
        var il = method.GetMethodBody()?.GetILAsByteArray();
        if (il is null)
        {
            yield break;
        }

        var typeArguments = method.DeclaringType?.IsGenericType == true ? method.DeclaringType.GetGenericArguments() : null;
        var methodArguments = method.IsGenericMethod ? method.GetGenericArguments() : null;
        var position = 0;
        while (position < il.Length)
        {
            short value = il[position];
            position++;
            if (value == TwoByteOpCodePrefix)
            {
                value = (short)(TwoByteOpCodeBase | il[position]);
                position++;
            }

            var code = OpCodesByValue[value];
            if (code.OperandType == OperandType.InlineMethod)
            {
                var token = BitConverter.ToInt32(il, position);
                MemberInfo? member = null;
                try
                {
                    member = method.Module.ResolveMember(token, typeArguments, methodArguments);
                }
                catch (ArgumentException)
                {
                }

                if (member is not null)
                {
                    yield return member;
                }
            }

            position += OperandSize(code, il, position);
        }
    }

    private static int OperandSize(OpCode code, byte[] il, int position) => code.OperandType switch
    {
        OperandType.InlineNone => 0,
        OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
        OperandType.InlineVar => 2,
        OperandType.InlineI8 or OperandType.InlineR => 8,
        OperandType.InlineSwitch => SwitchTargetSize + (SwitchTargetSize * BitConverter.ToInt32(il, position)),
        _ => TokenSize,
    };

    private static string Plain(Type type)
    {
        var name = type.Name;
        var arity = name.IndexOf(GenericArity);
        return arity < 0 ? name : name[..arity];
    }

    private static string OuterName(MethodBase method)
    {
        for (var type = method.DeclaringType; type is not null; type = type.DeclaringType)
        {
            if (GeneratedOwner(type.Name) is { } owner)
            {
                return owner;
            }
        }

        return GeneratedOwner(method.Name) ?? method.Name;
    }

    private static string? GeneratedOwner(string name)
    {
        if (!name.StartsWith(NameOpen))
        {
            return null;
        }

        var inner = name.TrimStart(NameOpen);
        var close = inner.IndexOf(NameClose);
        return close > 0 ? inner[..close] : null;
    }
}
