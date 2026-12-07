// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// The error codes a read skill hands to the model when it cannot answer. They are fixed words, never an exception message and never
/// a received value.
/// </summary>
public static class AssistantSkillErrors
{
    public const string InvalidId = "InvalidId";
    public const string InvalidParameter = "InvalidParameter";
    public const string NotFound = "NotFound";
    public const string PseudonymRefused = "PseudonymRefused";
    public const string SkillFailed = "SkillFailed";
    public const string TooManyCalls = "TooManyCalls";
    public const string OneActionPerTurn = "OneActionPerTurn";
    public const string SwitchedOffByServer = "SwitchedOffByServer";
    public const string ChannelUnavailable = "ChannelUnavailable";
    public const string OneNavigationPerTurn = "OneNavigationPerTurn";
}
