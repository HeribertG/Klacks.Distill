// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Assistant.Navigation;

/// <summary>
/// What the navigation skills asked for in the running turn (one per request scope): at most one navigation per turn, either "open the
/// add dialog of this kind" or "open the channel setup guide". It holds a fixed target only, never a free one, and changes no data; the
/// turn sends it as the event <c>navigate</c>.
/// </summary>
public sealed class AssistantNavigationTurnState
{
    private bool _used;

    private AssistantNavigationRequest? _pending;

    public void Reset()
    {
        _used = false;
        _pending = null;
    }

    public bool TryRequestAddAccount(SourceKind kind) => TryRequest(AssistantNavigationRequest.AddAccount(kind));

    public bool TryRequestChannelSetup() => TryRequest(AssistantNavigationRequest.ChannelSetup);

    public AssistantNavigationRequest? TakePending()
    {
        var pending = _pending;
        _pending = null;
        return pending;
    }

    private bool TryRequest(AssistantNavigationRequest request)
    {
        if (_used)
        {
            return false;
        }

        _used = true;
        _pending = request;
        return true;
    }
}
