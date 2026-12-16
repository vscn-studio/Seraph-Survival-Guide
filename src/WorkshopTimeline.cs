using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;

namespace SeraphSurvivalGuide;

internal sealed partial class WorkshopScene
{
    private const string Bundle = "toolsmith:tinkertoolparts";
    private readonly Dictionary<string, ItemStack> samples = [];
    private readonly List<string> passes = [];
    private float recipeTime;
    private int Clicks => grid.Sum(c => c.Quantity);
    private float PlacementTime => Clicks * .55f;
    private float CraftTime => Math.Max(1, tools.Count) * recipeTime + Math.Max(0, tools.Count - 1) * 1.5f;
    internal float Duration => Missing ? 6 : Forming ? (forming.Count - 1) * (step.Motion == "forge" ? .57f : .32f) + 2 :
        Grid ? PlacementTime + CraftTime + 2 : step.Motion switch
        {
            "work" when step.Layout == "bricks-1" => 4, "pair" or "assemble" => 4, "fuel" => 4.8f, "show" => 4,
            _ => step.Layout switch { "compass-0" => 11.5f, "candles-2" => 13, "reference" => 4, _ => 6 }
        };

    private GridRecipe FindOutput(string output)
    {
        var recipes = api.World.GridRecipes.Where(CanShowGrid);
        if (step.Motion == "join")
        {
            // Keep the illustrated material variant when several recipes share an output.
            recipes = recipes.Where(r => output.EndsWith('*')
                ? r.Output.ResolvedItemStack.Collectible.Code.ToString().StartsWith(output[..^1], StringComparison.Ordinal)
                : r.Output.ResolvedItemStack.Collectible.Code.ToString() == output);
            return recipes.OrderByDescending(r => r.ResolvedIngredients.Count(i =>
                i?.ResolvedItemStack?.Collectible.Code.ToString() is { } code && (code == step.Base || code == step.Part))).FirstOrDefault();
        }
        return output.EndsWith('*')
            ? recipes.FirstOrDefault(r => r.Output.ResolvedItemStack.Collectible.Code.ToString().StartsWith(output[..^1], StringComparison.Ordinal))
            : GuideContent.FindRecipes(recipes, output).FirstOrDefault();
    }

    private void PrepareBundle()
    {
        if (!models.TryGetValue(step.Base, out var head) || !models.TryGetValue(step.Part, out var handle)) return;
        var item = api.World.GetItem(new AssetLocation(Bundle));
        if (item?.Code?.ToString() != Bundle) return;
        var stack = new ItemStack(item);
        var top = new ItemStack(head.Item);
        var grip = new ItemStack(handle.Item);
        var builder = item.GetType().Assembly.GetType("Toolsmith.Client.MultiPartRenderingHelpers")
            ?.GetMethod("BuildToolRenderFromHeadAndHandle", [typeof(ItemStack),typeof(ItemStack),typeof(ItemStack),typeof(string),typeof(string)]);
        builder?.Invoke(null, [stack, top, grip, null, null]);
        stack.Attributes.SetItemstack("tinkeredToolHead", top);
        stack.Attributes.SetItemstack("tinkeredToolHandle", grip);
        samples[Bundle] = stack;
        Resolve(Bundle);
        if (step.Motion=="assemble" && step.Result!=null && samples.TryGetValue(step.Result,out var result))
        {
            var finish = item.GetType().Assembly.GetType("Toolsmith.Client.MultiPartRenderingHelpers")
                ?.GetMethod("BuildToolRenderFromAllSeparateParts",[typeof(ItemStack),typeof(ItemStack),typeof(ItemStack),typeof(ItemStack)]);
            if (finish!=null)
            {
                var complete = result.Clone();
                finish.Invoke(null,[complete,top.Clone(),grip.Clone(),null]);
                samples[step.Result] = complete;
                ResolveModel(step.Result);
            }
        }
    }

    private void PreparePasses(GridRecipe recipe)
    {
        if (tools.Count < 2) return;
        var item = api.World.GetItem(new AssetLocation("rkncrafting:unfinishedcraft"));
        if (item == null) { Missing = true; return; }
        var used = new TreeAttribute();
        for (int i = 0; i < tools.Count - 1; i++)
        {
            var stack = new ItemStack(item);
            stack.Attributes.SetItemstack("output", recipe.Output.ResolvedItemStack.Clone());
            stack.Attributes.SetInt("recipe", recipe.RecipeId);
            used.SetString(i.ToString(), samples[tools[i]].Collectible.Code.ToString());
            stack.Attributes["usedTools"] = used.Clone();
            string code = "#pass" + i;
            passes.Add(code);
            samples[code] = stack;
            Resolve(code);
        }
    }

    internal readonly record struct GridMoment(int Clicks, int Pass, bool Reload, bool Finished);
    internal GridMoment GridAt(float phase)
    {
        float t = Math.Max(0, phase * Duration - .65f);
        int clicks = Math.Min(Clicks, (int)(t / .55f));
        t -= PlacementTime;
        if (t < 0) return new(clicks, -1, false, false);
        if (t >= CraftTime) return new(Clicks, tools.Count, false, true);
        int pass = Math.Min(Math.Max(0, tools.Count - 1), (int)(t / (recipeTime + 1.5f)));
        return new(Clicks, pass, pass < tools.Count-1 && t - pass * (recipeTime + 1.5f) >= recipeTime, false);
    }

    internal (int Index, float Cycle) Stroke(float phase)
    {
        float beat = (Duration - 2) / (forming.Count - 1);
        float tick = Math.Clamp((phase * Duration - .75f) / beat, 0, forming.Count - 1);
        return ((int)tick, tick % 1);
    }

    internal float Seek(float phase, int direction)
    {
        if (Forming)
        {
            int i = Math.Clamp(Stroke(phase).Index + direction, 0, forming.Count - 1);
            return (.75f + (i + .03f) * (Duration - 2) / (forming.Count - 1)) / Duration;
        }
        List<float> stops = [0];
        for (int i = 1; i <= Clicks; i++) stops.Add((.66f + .55f * i) / Duration);
        for (int i = 0; i < tools.Count - 1; i++)
        {
            float t = .66f + PlacementTime + i * (recipeTime + 1.5f) + recipeTime;
            stops.Add(t / Duration);
            stops.Add((t + 1.5f) / Duration);
        }
        stops.Add(1);
        return direction > 0 ? stops.FirstOrDefault(t => t > phase + .0001f, 1) :
            stops.LastOrDefault(t => t < phase - .0001f);
    }

    internal string Cue(float phase)
    {
        string L(string key, params object[] args) => Lang.Get("seraphguide:cue-" + key, args);
        if (Missing) return "";
        if (step.Layout == "reference") return L("reference");
        if (Forming)
        {
            int i = Stroke(phase).Index;
            if (i == forming.Count - 1) return L(step.Motion == "clay" ? "raw" : "inventory");
            var next = forming.FrameAt(i + 1);
            return $"{i+1} / {forming.Count-1}    " + L(next.Action) + "    " +
                L("voxel", next.Contact.X+1, next.Contact.Z+1, next.Contact.Y+1);
        }
        if (Grid)
        {
            var state = GridAt(phase);
            if (state.Finished) return L("collect");
            if (state.Reload) return L("reload");
            if (state.Pass >= 0) return tools.Count == 0 ? L("empty") :
                L("use", ingredientNames[tools[state.Pass]]);
            int n = state.Clicks;
            foreach (var cell in grid)
            {
                if (n < cell.Quantity)
                    return L("slot", 2 + Math.Sign(cell.Center.Z), 2 + Math.Sign(cell.Center.X),
                        ingredientNames[cell.Code], n + 1, cell.Quantity);
                n -= cell.Quantity;
            }
        }
        if (step.Motion is "assemble" or "pair")
            return phase < .81f ? L(step.Motion) : L("release");
        if (step.Motion == "fuel") return L("wood", Math.Clamp((int)((phase-.06f)/.68f*4),0,4));
        if (step.Layout == "compass-0") return L("hold", Math.Clamp((int)(phase * Duration - .5f),0,10));
        if (step.Layout == "candles-2") return L("wax", Math.Min(6, (int)(phase * 6.5f)));
        if (step.Layout == "filter-coal") return L("coal", Math.Min(2,(int)(phase * 2.6f)));
        if (step.Layout == "glaze-1") return L(phase < .2f ? "glaze" : phase < .42f ? "bowl" : phase < .83f ? "seal" : "refire");
        if (step.Layout == "bricks-1") return L(phase < .3f ? "layer" : phase < .55f ? "mold" : "bricks");
        if (step.Layout == "glass-1") return L(phase < .55f ? "load" : phase < .91f ? "wait" : "collect");
        if (step.Layout == "seed-1" && phase >= .96f) return L("collect");
        if (step.Layout == "seed-1") return L("grow", Math.Min(8,1+(int)(phase * 8)));
        if (step.Layout is "loom-0" or "loom-1" or "soap-2" or "soap-0" or "hide-1" or "steep-0" or "brew-0" or "brew-1")
            return L(phase < .32f ? "load" : phase < .85f ? "wait" : "check");
        return L("demo");
    }
}
