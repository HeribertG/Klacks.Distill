// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// The fixed English words of the setup line Distill writes into the volatile prompt of a turn while the setup is incomplete: the
/// opening, the names of the guide's states, the lists, and the rule that leads a "how do I go on" to the next setup step. None of it
/// passes the pseudonym dictionary, and none of it is built from model, note or account text.
/// </summary>
public static class AssistantSetupStateTexts
{
    public const string Opening =
        "Setup state, written by Distill for this turn and current (you may state it as a result): AI model: ready; connected channels: ";

    public const string NoChannel = "none";

    public const string CountFormat = "{0} ({1})";

    public const string ListSeparator = ", ";

    public const string PartSeparator = "; ";

    public const string GuidePrefix = "channel setup guide: ";

    public const string NeverOpened = "never opened";

    public const string Choosing = "opened, no channel chosen yet";

    public const string Guiding = "running";

    public const string Postponed = "postponed (closed with \"Später\" or its close icon)";

    public const string Finished = "finished";

    public const string ComesBack = ", it opens by itself once more at the next start of Distill";

    public const string OpenPrefix = "open in the guide: ";

    public const string SkippedPrefix = "skipped: ";

    public const string LineEnd = ". ";

    public const string FirstChannelRule =
        "When the owner asks how to go on (for example \"weiter\", \"wie geht es weiter\", \"what next\", \"und jetzt?\"), the next "
        + "step is connecting a first channel: call " + AssistantSkillNames.OpenChannelSetup + ", which opens the channel setup guide on "
        + "his screen, and say so in one or two sentences instead of reporting notes, the pipeline or a fetch.";

    public const string OpenKindsRule =
        "When the owner asks how to go on (for example \"weiter\", \"wie geht es weiter\", \"what next\", \"und jetzt?\"), the next "
        + "step is the channels still open in the guide: call " + AssistantSkillNames.OpenChannelSetup + ", which continues the guide on "
        + "his screen, and say so in one or two sentences.";
}
