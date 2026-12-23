using System.Net;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace SeraphSurvivalGuide;

internal sealed record Course(string Id, string Chapter, string Mod, string[] Pages, Goal[] Steps)
{
    internal string Code => "seraph-" + Id;
}

internal sealed record Goal(string Action, string Target, int Count = 1, string Hint = null)
{
    internal bool Matches(string code) => code != null && (Target.EndsWith('*')
        ? code.StartsWith(Target[..^1], StringComparison.Ordinal) : Target == code);
}

// Use the same event stream, success sound and save format as the game's first steps.
internal sealed class FieldTutorial : TutorialBase, ITutorial
{
    internal readonly Course Course;
    internal readonly string Title;
    private GuideClient client;
    private bool loaded;
    internal TutorialStepBase Current => steps.FirstOrDefault(s => !s.Complete);
    string ITutorial.PageCode => "tutorial-" + Course.Code;

    internal FieldTutorial(ICoreClientAPI api, GuideClient client, Course course, string title,
        TutorialStepBase[] tasks) : base(api, course.Code)
    {
        this.client = client;
        Course = course;
        Title = title;
        addSteps(tasks);
    }

    protected override void initTutorialSteps() { }
    internal void SetClient(GuideClient value) => client = value;

    void ITutorial.Load()
    {
        if (loaded || PackFirstSteps.PlayerKey(capi) is not { } key) return;
        pageCode = Course.Code + "-" + key;
        Load();
        loaded = true;
    }

    void ITutorial.Restart()
    {
        ((ITutorial)this).Load();
        Restart();
    }

    void ITutorial.Skip(int count)
    {
        Skip(Math.Clamp(count, 0, steps.Count));
        Save();
    }

    bool ITutorial.OnStateUpdate(ActionBoolReturn<TutorialStepBase> update)
    {
        var active = Current;
        return active != null && OnStateUpdate(step => step == active && update(step));
    }

    List<TutorialStepBase> ITutorial.GetTutorialSteps(bool hud)
    {
        var visible = GetTutorialSteps(hud);
        if (client == null) return visible;
        return visible.Select(step => (TutorialStepBase)new FieldStepView(client, this, step, hud)).ToList();
    }
}

internal sealed class FieldStepView(GuideClient client, FieldTutorial course, TutorialStepBase step, bool hud)
    : TutorialStepBase
{
    public override bool Complete => step.Complete;
    public override void Skip() => step.Skip();
    public override void Restart() => step.Restart();

    public override RichTextComponentBase[] GetText(CairoFont font)
    {
        var content = new GuideContent(client);
        if (!Complete)
        {
            content.Text("<strong>" + WebUtility.HtmlEncode(course.Title) + "</strong>　" +
                (step.index + 1) + " / " + course.Course.Steps.Length);
            content.Line();
        }
        var parts = step.GetText(font);
        client.Highlight(step, parts);
        content.Parts.AddRange(GuideMarkup.NormalizeBreaks(client.Api, parts));
        if (!Complete)
        {
            content.Line();
            if (step is GoalStep { Grid: true } grid)
            {
                content.Recipe(grid.Goal.Target, hud);
                content.Line();
            }
            string code = course.Course.Code;
            if (client.IsActive(code))
                content.Button("skip", () => client.Advance(step, code));
            else content.Button("start-tutorial", () => client.StartCourse(code));
            content.Button("details", () => client.Open(course.Course.Pages.FirstOrDefault() ??
                "seraph-" + course.Course.Chapter));
            content.Button("lessons", () => client.Open("tab-tutorial"));
        }
        return content.Parts.ToArray();
    }
}

internal sealed class GoalStep : TutorialStepReceive
{
    internal readonly Goal Goal;
    private CollectibleObject example;
    internal bool Grid => Goal.Hint == "seraphguidepackage:grid";

    internal GoalStep(ICoreClientAPI api, Goal goal, int number, string domain)
        : base(api, domain + ":goal-" + goal.Action, _ => false, EnumReceiveType.Collect, goal.Count)
    {
        Goal = goal;
        code = "step-" + number;
    }

    private bool Matches(ItemStack stack) => Goal.Matches(stack?.Collectible?.Code?.ToString());

    private bool Set(int count)
    {
        count = Math.Min(Goal.Count, count);
        if (Complete || watcher.QuantityAchieved == count) return false;
        watcher.QuantityAchieved = count;
        return true;
    }

    public override bool OnItemStackReceived(ItemStack stack, string eventName) =>
        Goal.Action == "have" && Goal.Count == 1 && Matches(stack)
        && eventName is "onitemcrafted" or "onitemknapped" or "onitemclayformed" && Set(1);

    public override bool OnBlockPlaced(BlockPos pos, Block block, ItemStack held) =>
        Goal.Action == "place" && (Goal.Matches(block?.Code?.ToString()) || Matches(held))
        && Set(watcher.QuantityAchieved + 1);

    public override bool OnBlockLookedAt(BlockSelection selection) =>
        Goal.Action == "look" && Goal.Matches(selection?.Block?.Code?.ToString()) && Set(1);

    public override bool OnHotkeyPressed(string hotkeycode, KeyCombination keys) =>
        Goal.Action == "key" && hotkeycode == Goal.Target && Set(1);

    public override bool DoCheckPlayerInventory(IPlayerInventoryManager manager)
    {
        if (Goal.Action == "hold") return Matches(manager.ActiveHotbarSlot?.Itemstack) && Set(1);
        if (Goal.Action != "have") return false;
        int Count(IInventory inventory)
        {
            int total = 0;
            for (int i = 0; i < (inventory?.Count ?? 0); i++)
            {
                var stack = inventory[i]?.Itemstack;
                if (Matches(stack)) total += stack.StackSize;
            }
            return total;
        }
        int found = Count(manager.GetOwnInventory(GlobalConstants.hotBarInvClassName));
        if (found < Goal.Count) found += Count(manager.GetOwnInventory(GlobalConstants.backpackInvClassName));
        return Set(found);
    }

    private string TargetMarkup()
    {
        if (Goal.Action == "key") return "<hk>" + Goal.Target + "</hk>";
        example ??= GuideContent.ResolveTarget(capi.World, Goal.Target);
        string domain = text.Split(':')[0];
        if (example == null) return Lang.Get(domain + ":missing-target");
        string icon = $"<itemstack type=\"{example.ItemClass.Name()}\">{example.Code}</itemstack>";
        return Goal.Target.EndsWith('*') ? Lang.Get(domain + ":variant", icon) : icon;
    }

    public override RichTextComponentBase[] GetText(CairoFont font)
    {
        var value = Lang.Get(text, TargetMarkup(), watcher.QuantityAchieved, Goal.Count);
        if (Goal.Hint != null && Goal.Hint != "seraphguide:grid") value += "<br>" + Lang.Get(Goal.Hint);
        return VtmlUtil.Richtextify(capi, value, font);
    }
}
