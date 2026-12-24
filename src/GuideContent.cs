using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Util;
using Vintagestory.GameContent;

namespace SeraphSurvivalGuide;

internal sealed class GuideContent(GuideClient client)
{
    internal readonly List<RichTextComponentBase> Parts = [];
    private readonly ICoreClientAPI api = client.Api;
    internal void Text(string markup)
    {
        Parts.AddRange(GuideMarkup.NormalizeBreaks(api, VtmlUtil.Richtextify(api, markup,
            CairoFont.WhiteSmallText().WithFontSize(16).WithLineHeightMultiplier(1.1))));
    }

    internal void Line() => Parts.Add(new ClearFloatTextComponent(api, 2));

    internal void Button(string key, Action action) =>
        Parts.AddRange(GuideMarkup.SpacedLink(api, client.T(key), action));

    internal void Controls()
    {
        Text("<strong>" + client.Progress + "</strong>");
        Line();
        Button("steps", () => client.Open("tutorial-firststeps"));
        if (!client.Active && !client.Finished) Button("continue", () => client.Start());
        if (client.Active) Button(client.Showing ? "hide" : "show", client.Toggle);
        Button(client.Confirming ? "confirm-restart" : "restart", client.ConfirmRestart);
        Line();
    }

    internal static GridRecipe[] FindRecipes(IEnumerable<GridRecipe> recipes, string code)
    {
        var matching = recipes.Where(r => r.Enabled && r.ShowInCreatedBy && r.ResolvedIngredients?.Length > 0 &&
            r.Output?.ResolvedItemStack?.Collectible?.Code?.ToString() == code);
        if (code == "game:torch-basic-extinct-up")
            matching = matching.OrderByDescending(r => r.ResolvedIngredients.Any(i => i?.Code?.Path == "drygrass"));
        return matching.Take(6).ToArray();
    }

    internal static CollectibleObject ResolveTarget(IWorldAccessor world, string code)
    {
        var location = new AssetLocation(code);
        if (code.EndsWith('*'))
        {
            string prefix = location.Path[..^1];
            return world.Collectibles.FirstOrDefault(c => c?.Code != null && !c.IsMissing &&
                c.Code.Domain == location.Domain && c.Code.Path.StartsWith(prefix, StringComparison.Ordinal));
        }
        if (world.GetItem(location) is { IsMissing: false } item) return item;
        return world.GetBlock(location) is { IsMissing: false } block ? block : null;
    }

    private void OpenItem(ItemStack stack)
    {
        if (stack?.Collectible == null) return;
        string page = GuiHandbookItemStackPage.PageCodeForStack(stack);
        api.Event.EnqueueMainThreadTask(() => client.Open(page), "seraph-open-item");
    }

    internal void Recipe(string code, bool compact = false)
    {
        var recipes = FindRecipes(api.World.GridRecipes, code);
        if (compact && recipes.Length > 1) recipes = [recipes[0]];
        if (recipes.Length != 0)
        {
            try
            {
                double size = compact ? 22 : 38;
                var grid = new SlideshowGridRecipeTextComponent(api, recipes, size, EnumFloat.Inline,
                    OpenItem, ObjectCacheUtil.TryGet<ItemStack[]>(api, "handbookallstacks"))
                    { PaddingLeft = 4, PaddingRight = 10, VerticalAlign = EnumVerticalAlign.Top };
                var result = new SlideshowItemstackTextComponent(api, [recipes[0].Output.ResolvedItemStack],
                    size + 8, EnumFloat.Inline, OpenItem)
                {
                    ShowStackSize = true, VerticalAlign = EnumVerticalAlign.Middle,
                    overrideCurrentItemStack = grid.GenerateCurrentVisibleOutputStack
                };
                Parts.Add(grid);
                Parts.Add(new RichTextComponent(api, " = ", CairoFont.WhiteMediumText()) { VerticalAlign = EnumVerticalAlign.Middle });
                Parts.Add(result);
                return;
            }
            catch (ArgumentException e)
            {
                api.Logger.Warning("[SeraphSurvivalGuide] Recipe {0}: {1}", code, e.Message);
            }
        }

        // If a server removed a recipe, go to the actual handbook entry rather than inventing a grid.
        var collectible = ResolveTarget(api.World, code);
        if (collectible == null) return;
        var stack = new ItemStack(collectible);
        Parts.Add(new SlideshowItemstackTextComponent(api, [stack], 34, EnumFloat.Inline, OpenItem));
        Button("view", () => OpenItem(stack));
    }

    internal void Assembly(bool axe)
    {
        string head = axe ? "axehead-flint" : "knifeblade-flint";
        string tool = axe ? "axe-flint" : "knife-generic-flint";
        Item[] items = [api.World.GetItem(new AssetLocation(head)), api.World.GetItem(new AssetLocation("stick")),
            api.World.GetItem(new AssetLocation(tool))];
        if (items.Any(item => item == null)) return;
        for (int i = 0; i < items.Length; i++)
        {
            if (i > 0)
                Parts.Add(new RichTextComponent(api, i == 1 ? "  +  " : "  →  ", CairoFont.WhiteMediumText())
                    { VerticalAlign = EnumVerticalAlign.Middle });
            Parts.Add(new SlideshowItemstackTextComponent(api, [new ItemStack(items[i])], 42, EnumFloat.Inline, OpenItem)
                { Background = true, VerticalAlign = EnumVerticalAlign.Middle });
        }
    }
}

internal sealed class ProtectionNotice : RichTextComponent
{
    private readonly GuideClient client;
    private string clock;
    internal int Seconds { get; private set; }

    internal ProtectionNotice(GuideClient client, int seconds)
        : base(client.Api, "", CairoFont.WhiteSmallText().WithFontSize(13).WithColor([1, .32, .32, 1]))
    {
        this.client = client;
        SetTime(seconds);
    }

    internal void SetTime(int seconds)
    {
        Seconds = seconds;
        clock = $"{seconds / 60:00}:{seconds % 60:00}";
        DisplayText = client.T("protection", clock);
    }

    public override EnumCalcBoundsResult CalcBounds(TextFlowPath[] flowPath, double currentLineHeight,
        double offsetX, double lineY, out double nextOffsetX)
    {
        // Measure with wide digits so e.g. 11:11 doesn't pull an extra character
        // onto the first line. Keep the native language's wrapping for the prose.
        const string sample = "88:88";
        var lines = textUtil.Lineize(Font, DisplayText.Replace(clock, sample), linebreak, flowPath, offsetX, lineY);
        var timedLine = Array.Find(lines, line => line.Text.Contains(sample));
        if (timedLine == null)
            return base.CalcBounds(flowPath, currentLineHeight, offsetX, lineY, out nextOffsetX);

        timedLine.Text = timedLine.Text.Replace(sample, clock);
        Lines = lines;
        BoundsPerLine = Array.ConvertAll(lines, line => line.Bounds);
        nextOffsetX = lines[^1].NextOffsetX + lines[^1].Bounds.Width;
        return lines.Length > 1 ? EnumCalcBoundsResult.Multiline : EnumCalcBoundsResult.Continue;
    }
}

// These wrappers are presentation-only. State transitions and saves always use the original steps.
internal sealed class PresentedStep(GuideClient client, TutorialStepBase step, bool hud) : TutorialStepBase
{
    public override bool Complete => step.Complete;
    public override void Skip() => step.Skip();
    public override void Restart() => step.Restart();

    public override RichTextComponentBase[] GetText(CairoFont font)
    {
        var content = new GuideContent(client);
        var id = step.text.Split(':')[1];
        var parts = step.GetText(font);
        client.Highlight(step, parts);
        content.Parts.AddRange(GuideMarkup.NormalizeBreaks(client.Api, parts));
        string recipe = id switch
        {
            "basket" => "game:basket-normal-reed",
            "starter" or "vanilla-starter" => "game:firestarter",
            "torch" or "vanilla-torch" => "game:torch-basic-extinct-up",
            _ => null
        };
        if (recipe != null)
        {
            content.Line();
            content.Recipe(recipe, hud);
        }
        if (!hud && id is "pairknife" or "pairaxe")
        {
            content.Line();
            content.Assembly(id.EndsWith("axe"));
        }
        if (!Complete)
        {
            content.Line();
            if (client.Active)
                content.Button(PackFirstSteps.IsLesson(id) ? "got-it" : "skip", () => client.Advance(step));
            else content.Button("continue", () => client.Start());
            var target = GuideBook.ForStep(id);
            content.Button("details", () => client.Open(target));
            content.Button("menu", () => client.Open("seraph-quickstart"));
            if (hud && client.ProtectionSeconds is > 0 and var seconds)
            {
                content.Parts.Add(new ClearFloatTextComponent(client.Api));
                content.Parts.Add(new ProtectionNotice(client, seconds));
            }
        }
        return content.Parts.ToArray();
    }
}
