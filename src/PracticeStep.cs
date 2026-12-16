using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.GameContent;

namespace SeraphSurvivalGuide;

// Preserve the previous "achieved" save format. A short feedback interval makes
// the final green key visible before the normal tutorial tick advances the HUD.
internal sealed class PracticeStep : TutorialStepReceive
{
    internal const string Roster = "vsscs-tribe-roster";
    internal const string Rest = "vsslssmod-closed-eye-k";
    internal const string Pressure = "vsslssmod-pressure-hold-p";
    private readonly ICoreClientAPI api;
    private readonly HashSet<string> seen = [];
    private long? advanceAt;

    internal PracticeStep(ICoreClientAPI api, string id, string key)
        : base(api, key, _ => false, EnumReceiveType.Collect, 1)
    {
        this.api = api;
        code = id;
    }

    public override void Restart()
    {
        base.Restart();
        seen.Clear();
        advanceAt = null;
    }

    internal bool Seen(string key) => Complete || seen.Contains(key);

    private bool Mark(string key, bool done)
    {
        if (advanceAt != null || Complete) return false;
        if (done) advanceAt = api.ElapsedMilliseconds + 600;
        return seen.Add(key) || done;
    }

    public override bool OnHotkeyPressed(string hotkeycode, KeyCombination keyComb) =>
        (code, hotkeycode) switch
        {
            ("drink", "characterdialog") => Mark(hotkeycode, false),
            ("shelter", "sitdown" or Rest) or ("care", Pressure or "characterdialog") => Mark(hotkeycode, true),
            _ => false
        };

    public override bool OnAction(EnumEntityAction action, bool on) =>
        on && action == EnumEntityAction.FloorSit && OnHotkeyPressed("sitdown", null);

    // The survival mod consumes the mouse event. Use its server notifications
    // so that washing, cancellation and failed drinking cannot award the step.
    internal bool DrinkMessage(string message, string start, string result)
    {
        if (code != "drink" || string.IsNullOrEmpty(message)) return false;
        if (message == start) return Mark("shift", false);
        var parts = result?.Split(["{0}", "{1}"], StringSplitOptions.None);
        if (parts?.Length != 3 || !message.StartsWith(parts[0], StringComparison.Ordinal)
            || !message.EndsWith(parts[2], StringComparison.Ordinal)
            || !message.Contains(parts[1], StringComparison.Ordinal)) return false;
        return Mark("shift", true);
    }

    internal bool MenuOpened() => code == "community" && Mark(Roster, true);

    public override bool DoCheckPlayerInventory(IPlayerInventoryManager manager)
    {
        if (advanceAt != null)
        {
            if (api.ElapsedMilliseconds < advanceAt) return false;
            Skip();
            return true;
        }
        if (code == "community")
            return api.Gui.OpenedGuis?.Any(g => g.GetType().Name == "CivilizationCoreHud" && g.DisableMouseGrab) == true
                && MenuOpened();
        if (code == "shelter" && api.World.Player?.Entity?.Controls?.FloorSitting == true)
            return Mark("sitdown", true);
        return code is "care" or "drink" && api.Gui.OpenedGuis?.Any(g => g.ToggleKeyCombinationCode == "characterdialog") == true
            && OnHotkeyPressed("characterdialog", null);
    }

    public override RichTextComponentBase[] GetText(CairoFont font)
    {
        string markup = Lang.Get(text);
        foreach (var key in seen)
        {
            var tag = "<hk>" + key + "</hk>";
            if (key == "shift") tag += " + <hk>secondarymouse</hk>";
            markup = markup.Replace(tag, "<font color=\"#99ff99\">" + tag + "</font>");
        }
        return VtmlUtil.Richtextify(api, Lang.Get("tutorialstep-numbered", index + 1, markup), font);
    }
}
