// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Presentation.Constants;

/// <summary>
/// The English problem texts and field keys of the channel setup routes; the UI shows its own text by status and field. Like every
/// rule text of this API they never repeat a submitted value.
/// </summary>
public static class ChannelSetupErrorTexts
{
    public const string KindsKey = "Kinds";
    public const string KindKey = "kind";

    public const string KindUnavailable = "A chosen kind cannot be connected on this installation.";
    public const string KindUnknown = "The kind is not a known source kind.";
}
