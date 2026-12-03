// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using System.Reflection.Emit;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// Finds every method whose compiled body creates an instance through a given constructor, by walking the IL of each method and
/// constructor (lambdas, local functions, iterator and async state machines included, since the compiler emits them as methods of
/// nested types). The source form does not matter: <c>new T(...)</c>, a target-typed <c>new(...)</c> or a collection element all
/// compile to the same <c>newobj</c>. Not seen: creation through reflection (<c>Activator</c>, <c>ConstructorInfo.Invoke</c>,
/// <c>GetUninitializedObject</c>), which leaves no <c>newobj</c> of the constructor in the IL.
/// </summary>
internal static class ConstructorCallSites
{
    private const byte TwoByteOpCodePrefix = 0xFE;
    private const int TwoByteOpCodeBase = 0xFE00;
    private const int TokenBytes = 4;
    private const int SwitchTargetBytes = 4;

    private const BindingFlags EveryDeclaredMember =
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    private static readonly Dictionary<short, OpCode> OpCodesByValue = typeof(OpCodes)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Select(field => (OpCode)field.GetValue(null)!)
        .ToDictionary(opCode => opCode.Value);

    internal static IReadOnlyList<MethodBase> MethodsCreating(ConstructorInfo constructor, IEnumerable<Type> types) =>
        types
            .SelectMany(type => type.GetMethods(EveryDeclaredMember).Cast<MethodBase>().Concat(type.GetConstructors(EveryDeclaredMember)))
            .Where(method => Creates(method, constructor))
            .ToList();

    internal static Type TopLevelType(Type type)
    {
        var current = type;
        while (current.DeclaringType is not null)
        {
            current = current.DeclaringType;
        }

        return current;
    }

    private static bool Creates(MethodBase method, ConstructorInfo constructor)
    {
        var il = method.GetMethodBody()?.GetILAsByteArray();
        if (il is null)
        {
            return false;
        }

        var position = 0;
        while (position < il.Length)
        {
            int value = il[position++];
            if (value == TwoByteOpCodePrefix)
            {
                value = TwoByteOpCodeBase | il[position++];
            }

            var opCode = OpCodesByValue[unchecked((short)value)];
            if (opCode.OperandType == OperandType.InlineSwitch)
            {
                position += TokenBytes + (SwitchTargetBytes * BitConverter.ToInt32(il, position));
                continue;
            }

            if ((opCode == OpCodes.Newobj || opCode == OpCodes.Call) && Resolve(method, BitConverter.ToInt32(il, position)) == constructor)
            {
                return true;
            }

            position += OperandBytes(opCode.OperandType);
        }

        return false;
    }

    private static MethodBase? Resolve(MethodBase method, int token)
    {
        try
        {
            return method.Module.ResolveMethod(
                token,
                method.DeclaringType is { IsGenericType: true } declaring ? declaring.GetGenericArguments() : null,
                method.IsGenericMethod ? method.GetGenericArguments() : null);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private static int OperandBytes(OperandType operandType) => operandType switch
    {
        OperandType.InlineNone => 0,
        OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
        OperandType.InlineVar => 2,
        OperandType.InlineI8 or OperandType.InlineR => 8,
        _ => 4,
    };
}
