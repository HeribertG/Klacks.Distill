// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Frozen;
using System.Reflection;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Infrastructure.Telegram;

/// <summary>
/// The one positive list of MTProto requests Distill may send (owner decision 4, design 5.1), per connection purpose; every request
/// type not named here is refused. The protocol requests the library makes by itself and that pass the client's <c>Invoke</c>
/// override (configuration, keep-alive, salts, update state after a reconnect; T0 result R6) are allowed for every purpose. Of the
/// library's eleven wrapper types only <c>invokeWithLayer</c>, <c>initConnection</c> and <c>invokeWithoutUpdates</c> are allowed, and
/// only when what they carry (read from their public field <c>query</c>, to the innermost request, at most
/// <see cref="MaxWrapperDepth"/> deep) is allowed; the other wrappers (after-message, message range, takeout, business connection,
/// integrity and captcha tokens) are refused whatever they carry. <c>auth.logOut</c>, the only write Distill makes to Telegram, is
/// allowed only inside the explicit log-out scope (decision D27) and only for a sign-in (a session Distill does not keep: a duplicate
/// account, another Telegram user at a renewal, a failure after authorization) or a removal. Everything else is refused: sending,
/// editing, deleting, read marking (<c>messages.readHistory</c>, <c>messages.readMentions</c>, …), receipt confirmation
/// (<c>messages.receivedMessages</c>), status (<c>account.updateStatus</c>), typing, registration, downloads, contacts, secret chats.
/// Below the interception point, before any account data exists: the unencrypted key exchange (<c>req_pq_multi</c>,
/// <c>req_DH_params</c>, <c>set_client_DH_params</c>, sent through the library's internal bare path) and the protocol frames the
/// library writes directly (acknowledgements, the answer to a server ping, message containers); none of them carries account data.
/// </summary>
public static class TelegramMethodAllowList
{
    public const int MaxWrapperDepth = 8;

    private const string InnerQueryField = "query";
    private const string NoRequestName = "none";
    private const char GenericArityMarker = '`';

    private static readonly FrozenSet<Type> WrapperDefinitions = new[]
    {
        typeof(TL.Methods.InvokeWithLayer<>),
        typeof(TL.Methods.InitConnection<>),
        typeof(TL.Methods.InvokeWithoutUpdates<>),
    }.ToFrozenSet();

    private static readonly FrozenSet<Type> Protocol = new[]
    {
        typeof(TL.Methods.Help_GetConfig),
        typeof(TL.Methods.Ping),
        typeof(TL.Methods.PingDelayDisconnect),
        typeof(TL.Methods.GetFutureSalts),
        typeof(TL.Methods.Updates_GetState),
    }.ToFrozenSet();

    private static readonly FrozenSet<Type> SignIn = new[]
    {
        typeof(TL.Methods.Auth_SendCode),
        typeof(TL.Methods.Auth_ResendCode),
        typeof(TL.Methods.Auth_SignIn),
        typeof(TL.Methods.Account_GetPassword),
        typeof(TL.Methods.Auth_CheckPassword),
        typeof(TL.Methods.Users_GetUsers),
    }.ToFrozenSet();

    private static readonly FrozenSet<Type> Pass = new[]
    {
        typeof(TL.Methods.Messages_GetDialogs),
        typeof(TL.Methods.Messages_GetPinnedDialogs),
        typeof(TL.Methods.Messages_GetHistory),
        typeof(TL.Methods.Messages_Search),
        typeof(TL.Methods.Users_GetUsers),
    }.ToFrozenSet();

    private static readonly FrozenSet<Type> Test = new[] { typeof(TL.Methods.Users_GetUsers) }.ToFrozenSet();

    private static readonly FrozenSet<Type> Nothing = FrozenSet<Type>.Empty;

    private static readonly FrozenSet<TelegramConnectionPurpose> LogOutPurposes =
        new[] { TelegramConnectionPurpose.SignIn, TelegramConnectionPurpose.Removal }.ToFrozenSet();

    private static readonly Type LogOut = typeof(TL.Methods.Auth_LogOut);

    public static IReadOnlyCollection<Type> Wrappers => WrapperDefinitions;

    public static IReadOnlyCollection<Type> AllowedFor(TelegramConnectionPurpose purpose) =>
        Protocol.Concat(ByPurpose(purpose)).ToHashSet();

    public static bool IsAllowed(object query, TelegramConnectionPurpose purpose, bool inLogOutScope) =>
        RefusedRequestName(query, purpose, inLogOutScope) is null;

    /// <returns>Null when the request may be sent, else the plain type name of the refused request</returns>
    public static string? RefusedRequestName(object? query, TelegramConnectionPurpose purpose, bool inLogOutScope)
    {
        var current = query;
        for (var depth = 0; depth <= MaxWrapperDepth; depth++)
        {
            if (current is null)
            {
                return NoRequestName;
            }

            var type = current.GetType();
            if (!IsAllowedWrapper(type))
            {
                return IsAllowedRequest(type, purpose, inLogOutScope) ? null : NameOf(type);
            }

            current = InnerQuery(current);
        }

        return NameOf(query!.GetType());
    }

    public static string NameOf(Type type)
    {
        var name = type.Name;
        var arity = name.IndexOf(GenericArityMarker, StringComparison.Ordinal);
        return arity < 0 ? name : name[..arity];
    }

    private static bool IsAllowedRequest(Type type, TelegramConnectionPurpose purpose, bool inLogOutScope) =>
        type == LogOut
            ? inLogOutScope && LogOutPurposes.Contains(purpose)
            : Protocol.Contains(type) || ByPurpose(purpose).Contains(type);

    private static FrozenSet<Type> ByPurpose(TelegramConnectionPurpose purpose) => purpose switch
    {
        TelegramConnectionPurpose.SignIn => SignIn,
        TelegramConnectionPurpose.Pass => Pass,
        TelegramConnectionPurpose.Test => Test,
        _ => Nothing,
    };

    private static bool IsAllowedWrapper(Type type) => type.IsGenericType && WrapperDefinitions.Contains(type.GetGenericTypeDefinition());

    private static object? InnerQuery(object wrapper) =>
        wrapper.GetType().GetField(InnerQueryField, BindingFlags.Public | BindingFlags.Instance)?.GetValue(wrapper);
}
