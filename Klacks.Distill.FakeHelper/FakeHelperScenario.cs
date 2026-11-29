// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.FakeHelper;

/// <summary>
/// What the fake helper does, read from <see cref="FileName"/> in its working directory (written by the test): its mode, the network
/// it names in <c>hello</c>, the own key it reports, and the raw <c>message</c> lines it delivers in a drain, one at a time, each after
/// the answer to the previous one.
/// </summary>
internal sealed class FakeHelperScenario
{
    internal const string FileName = "fake-helper-scenario.json";
    internal const string ModeNormal = "normal";
    internal const string ModeIgnoreEof = "ignoreEof";
    internal const string ModeCrashAfterHello = "crashAfterHello";
    internal const string ModeSilent = "silent";

    public string Mode { get; set; } = ModeNormal;

    public string Network { get; set; } = "whatsapp";

    public string SelfKey { get; set; } = "2X6XV2P3CR47AGJDN44N6BEHER";

    public List<string> Messages { get; set; } = [];
}
