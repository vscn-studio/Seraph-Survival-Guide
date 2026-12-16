using HarmonyLib;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.GameContent;

namespace SeraphSurvivalGuide;

internal sealed record Workshop(string Mod, string Chapter, string Title, string[] Pages, SceneStep[] Steps);
internal sealed record SceneStep(string Text, string Base, string Part = null, string Motion = "show", string Result = null, string[] Props = null, string Layout = null);

internal sealed class VisualLibrary : IDisposable
{
    private readonly GuideClient client;
    private readonly Harmony patches = new("seraphguide.handbook");
    private VisualDialog dialog;
    private volatile Workshop[] lessons = [];
    private HashSet<string> recipeDomains = [];
    private HashSet<string> craftable;
    private static VisualLibrary current;

    internal VisualLibrary(GuideClient client)
    {
        this.client = client;
        current = this;
        patches.Patch(AccessTools.Method(typeof(ModSystemSurvivalHandbook), "onComposePage"),
            prefix: new HarmonyMethod(typeof(VisualLibrary), nameof(AddButton)));
        patches.Patch(AccessTools.Method(typeof(ModSystemTutorial), "StopActiveTutorial"),
            postfix: new HarmonyMethod(typeof(VisualLibrary), nameof(Stopped)));
        foreach (var method in new[] { "DoRender3DOpaque", "DoRender3DOpaqueBatched", "DoRender2D" })
            patches.Patch(AccessTools.Method(typeof(EntityPlayerShapeRenderer), method),
                prefix: new HarmonyMethod(typeof(VisualLibrary), nameof(RenderPlayer)));
        patches.Patch(AccessTools.Method(typeof(EntityBehaviorNameTag), "OnRenderFrame"),
            prefix: new HarmonyMethod(typeof(VisualLibrary), nameof(RenderName)));
    }

    private static void Stopped() => current?.client.EndProtection();

    private static bool RenderPlayer(EntityPlayer ___entityPlayer) =>
        ___entityPlayer == null || !___entityPlayer.WatchedAttributes.GetBool(BeginnerProtection.HiddenKey)
        || ___entityPlayer == current?.client.Api.World.Player?.Entity;

    private static bool RenderName(EntityBehaviorNameTag __instance) =>
        __instance.entity is not EntityPlayer player || RenderPlayer(player);

    internal void Load(Chapter[] chapters)
    {
        var assets = client.Api.Assets;
        var available = new List<Workshop>();
        recipeDomains = assets.TryGet(client.Domain + ":config/recipe-domains.json")
            ?.ToObject<string[]>().ToHashSet() ?? [];
        craftable = null;
        foreach (var loc in assets.GetLocations("config/seraphguide/").Where(l => l.Path.EndsWith(".json")))
        {
            try
            {
                foreach (var lesson in assets.Get(loc).ToObject<Workshop[]>())
                    if (lesson.Steps?.Length > 0 && (lesson.Mod == "game" || client.HasMod(lesson.Mod))
                        && chapters.Any(c => c.Id == lesson.Chapter))
                        available.Add(lesson);
            }
            catch (Exception e) { client.Api.Logger.Warning("[seraphguide] {0}: {1}", loc, e.Message); }
        }
        lessons = available.ToArray();
    }

    private Workshop[] ForPage(GuiHandbookPage page)
    {
        var stack = (page as GuiHandbookItemStackPage)?.Stack;
        var item = stack?.Collectible?.Code;
        var options = Match(lessons, page.PageCode, item?.ToString());
        if (item == null || !recipeDomains.Contains(item.Domain)) return options;
        // Item pages for other workpieces get the live, enabled recipe. Exclude
        // unresolved wildcards: guessing a material can show an invalid grid.
        craftable ??= client.Api.World.GridRecipes.Where(WorkshopScene.CanShowGrid)
            .Select(r => r.Output.ResolvedItemStack.Collectible.Code.ToString()).ToHashSet();
        if (!craftable.Contains(item.ToString())) return options;
        var grid = new Workshop(item.Domain, "", stack.GetName(), [],
            [new SceneStep("seraphguide:recipe", "game:soil-medium-none", Motion: "grid", Result: item.ToString())]);
        return [.. options, grid];
    }

    internal static Workshop[] Match(Workshop[] all, string page, string code)
    {
        if (page is "seraph-quickstart" or "tutorial-firststeps") return all;
        if (code == null)
            return all.Where(w => page == "seraph-" + w.Chapter || w.Pages.Contains(page)).ToArray();

        // An item may be both an ingredient and an output. Show its own workshop first.
        bool Matches(string pattern) => pattern != null && (pattern == code ||
            pattern.EndsWith('*') && code.StartsWith(pattern[..^1], StringComparison.Ordinal));
        return all.Where(w => w.Steps.Any(s => Matches(s.Result) || Matches(s.Base) || Matches(s.Part) || s.Props?.Any(Matches) == true))
            .OrderByDescending(w => w.Steps.Any(s => Matches(s.Result))).ToArray();
    }

    [System.Runtime.CompilerServices.UnsafeAccessor(System.Runtime.CompilerServices.UnsafeAccessorKind.Field, Name = "InsideClipBounds")]
    private static extern ref ElementBounds Clip(GuiComposer composer);

    private static void AddButton(GuiHandbookPage __0, GuiComposer __1)
    {
        var library = current;
        if (library == null || Clip(__1) == null) return;
        var matches = library.ForPage(__0);
        var example = (__0 as GuiHandbookItemStackPage)?.Stack?.Clone();
        if (matches.Length == 0) return;

        // The game scrolls only the last richtext element. Leave it and its bounds
        // untouched, and put the native control in the same row as Pause game.
        var clip = Clip(__1).FlatCopy();
        __1.EndClip().AddToggleButton(library.client.T("visual"), CairoFont.WhiteDetailText(), _ =>
        {
            library.client.Api.Event.EnqueueMainThreadTask(() =>
            {
                library.dialog ??= new VisualDialog(library.client.Api);
                library.dialog.Show(matches,example);
            }, "seraphguide-workshop");
        }, ElementBounds.Fixed(260, -5, 100, 22), "seraphguide-visual")
            .BeginClip(clip);
        __1.GetToggleButton("seraphguide-visual").Toggleable = false;
    }

    internal void RefreshBindings() => dialog?.RefreshBindings();

    public void Dispose()
    {
        current = null;
        patches.UnpatchAll(patches.Id);
        dialog?.TryClose();
        dialog?.Dispose();
    }
}

