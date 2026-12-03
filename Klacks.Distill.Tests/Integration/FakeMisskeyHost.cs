// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Tests.Infrastructure;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// One Misskey server behind <see cref="StrictMisskeyServer"/>: the notifications and chat messages it holds (<see cref="Lists"/>), its
/// meta answer, the token its MiAuth session hands out once after <see cref="Approved"/> is set, and the one token its read routes
/// accept. Every route answer can be replaced through <see cref="Handler"/>; <see cref="CheckScript"/> replaces the MiAuth check.
/// </summary>
/// <param name="host">The server host, in its normalised form</param>
internal sealed class FakeMisskeyHost(string host) : IDisposable
{
    internal const string DefaultToken = "abcdefghij0123456789ABCDEFGHIJ01";
    internal const string MetaPath = "api/meta";
    internal const string OwnName = "owner";

    private bool _handedOut;

    internal string Host { get; } = host;

    internal FakeMisskeyServer Lists { get; } = CreateLists(host);

    internal FakeMisskeyHttpHandler Handler => Lists.Handler;

    internal string Token { get; set; } = DefaultToken;

    internal string OwnUserId { get; set; } = MisskeyTestJson.OwnUserId;

    internal string UserName { get; set; } = OwnName;

    internal bool Approved { get; set; }

    internal Func<FakeHttpRequest, FakeHttpAnswer>? CheckScript { get; set; }

    internal IReadOnlyList<FakeHttpRequest> ListRequests => Lists.ListRequests;

    internal IReadOnlyList<FakeHttpRequest> ChatRequests => Lists.ChatRequests;

    internal IReadOnlyList<FakeHttpRequest> NoteRequests => Handler.RequestsFor(FakeMisskeyServer.NotePath);

    internal IReadOnlyList<FakeHttpRequest> MessageRequests => Handler.RequestsFor(FakeMisskeyServer.MessagePath);

    internal FakeHttpAnswer Check(FakeHttpRequest request)
    {
        if (CheckScript is not null)
        {
            return CheckScript(request);
        }

        if (!Approved || _handedOut)
        {
            return FakeHttpAnswer.Json(MisskeyTestJson.CheckPending());
        }

        _handedOut = true;
        return FakeHttpAnswer.Json(MisskeyTestJson.CheckOk(Token, OwnUserId, UserName));
    }

    public void Dispose() => Lists.Dispose();

    private static FakeMisskeyServer CreateLists(string host)
    {
        var lists = new FakeMisskeyServer();
        lists.Handler.OnJson(MetaPath, MisskeyTestJson.Meta(uri: "https://" + host));
        return lists;
    }
}
