using System.Net;
using HarmonyLib;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.GameContent;
using Vintagestory.API.Config;

namespace SeraphSurvivalGuide;

internal sealed class TutorialCatalog
{
    private readonly ICoreClientAPI api;
    private readonly Dictionary<string, FieldTutorial> courses = [];
    private readonly Chapter[] chapters;
    internal IEnumerable<FieldTutorial> All => courses.Values;

    internal TutorialCatalog(ICoreClientAPI api, Chapter[] chapters)
    {
        this.api = api;
        this.chapters = chapters;
        var scenes = new List<Workshop>();
        foreach (var loc in api.Assets.GetLocations("config/seraphguide/").Where(l => l.Path.EndsWith(".json")))
        {
            try
            {
                scenes.AddRange(api.Assets.Get(loc).ToObject<Workshop[]>()
                    .Where(w => w.Steps?.Length > 0 && chapters.Any(c => c.Id == w.Chapter) &&
                        (w.Mod == "game" || api.ModLoader?.GetMod(w.Mod) != null)));
            }
            catch (Exception e) { api.Logger.Warning("[seraphguide] {0}: {1}", loc, e.Message); }
        }

        foreach (var workshop in scenes)
        {
            var goals = workshop.Steps.Select(s => MakeGoal(api, s)).Where(g => g != null).ToArray();
            Add(new Course(workshop.Title.Split(':').Last(), workshop.Chapter, workshop.Mod,
                workshop.Pages ?? [], goals), Lang.Get(workshop.Title));
        }

        var covered = scenes.SelectMany(w => w.Steps).Select(s => s.Result).Where(s => s != null).ToHashSet();
        foreach (var chapter in chapters)
        foreach (var output in chapter.Recipes.Where(code => !covered.Contains(code)))
        {
            var item = api.World.GetItem(new AssetLocation(output));
            var block = api.World.GetBlock(new AssetLocation(output));
            var collectible = (CollectibleObject)item ?? block;
            if (collectible == null) continue;
            int index = Array.IndexOf(chapter.Recipes, output);
            Add(new Course("recipe-" + chapter.Id + "-" + index, chapter.Id, collectible.Code.Domain, [],
                [new Goal(block != null ? "place" : "have", collectible.Code.ToString(), 1, "seraphguidepackage:grid")]),
                collectible.GetHeldItemName(new ItemStack(collectible)));
        }
        if (chapters.Any(c => c.Id == "village") && api.ModLoader?.GetMod("vsscsmod") != null)
            Add(new Course("community-menu", "village", "vsscsmod", ["vsscs-tribe-roster"],
                [new Goal("key", "vsscs-tribe-roster")]), Lang.Get("seraphguidepackage:community-menu"));
    }

    private static Goal MakeGoal(ICoreClientAPI api, SceneStep step)
    {
        string target;
        string action;
        if (step.Result != null)
        {
            target = step.Result;
            action = step.Motion is "knap" or "clay" or "forge" or "grid" ? "have" :
                target.EndsWith('*') || api.World.GetBlock(new AssetLocation(target)) != null ? "place" : "have";
        }
        else if (step.Motion is "stack" or "line" or "front")
        {
            target = step.Part ?? step.Base;
            action = "place";
        }
        else if (step.Motion is "feed" or "work" or "join" or "drain")
        {
            target = step.Part ?? step.Base;
            action = "hold";
        }
        else
        {
            target = step.Base;
            action = target != null && (target.EndsWith('*') || api.World.GetBlock(new AssetLocation(target)) != null)
                ? "look" : "hold";
        }
        if (target == null) return null;
        return new Goal(action, target, 1, step.Text);
    }

    private CollectibleObject ResolveOutput(string code) =>
        (CollectibleObject)api.World.GetItem(new AssetLocation(code)) ?? api.World.GetBlock(new AssetLocation(code));

    private void Add(Course course, string title)
    {
        if (course.Steps.Length == 0 || courses.ContainsKey(course.Code)) return;
        var tasks = course.Steps.Select((goal, i) =>
        {
            var collectible = ResolveOutput(goal.Target.TrimEnd('*')) ??
                new Item { Code = new AssetLocation(goal.Target.TrimEnd('*')) };
            return (TutorialStepBase)new GoalStep(api, goal, i, new ItemStack(collectible), "seraphguidepackage");
        }).ToArray();
        courses.Add(course.Code, new FieldTutorial(api, null, course, title, tasks));
    }

    internal FieldTutorial ForPage(GuiHandbookPage page)
    {
        if (page is GuiHandbookItemStackPage itemPage && itemPage.Stack?.Collectible?.Code is { } code)
        {
            var found = courses.Values.FirstOrDefault(c => c.Course.Steps.Any(g => g.Matches(code.ToString())));
            if (found != null) return found;
        }
        if (page is GuiHandbookTextPage text)
        {
            string chapter = text.PageCode.StartsWith("seraph-") ? text.PageCode["seraph-".Length..] : null;
            chapter ??= chapters.FirstOrDefault(c => c.Pages.Contains(text.PageCode))?.Id;
            var match = courses.Values.FirstOrDefault(c => c.Course.Chapter == chapter);
            return match ?? courses.Values.FirstOrDefault(c => c.Course.Pages.Contains(text.PageCode));
        }
        return null;
    }

    internal FieldTutorial ForCode(string code) => courses.GetValueOrDefault(code);

    internal bool IsFirstStepsPage(GuiHandbookPage page) => page is GuiHandbookTextPage text &&
        (text.PageCode is "seraph-quickstart" or "seraph-controls" ||
            chapters.Any(c => c.Id == "controls" && c.Pages.Contains(text.PageCode)));

    internal void Register(ModSystemTutorial system, GuideClient client)
    {
        foreach (var course in courses.Values)
        {
            course.SetClient(client);
            system.Tutorials[course.Course.Code] = course;
        }
    }

    internal void SetTitle(GuiHandbookTutorialPage page)
    {
        string code = page.PageCode["tutorial-".Length..];
        if (courses.TryGetValue(code, out var course)) page.Title = course.Title;
    }
}

internal static class HandbookTutorialButton
{
    private static TutorialProtection current;
    internal static void Install(TutorialProtection protection, Harmony harmony)
    {
        current = protection;
        harmony.Patch(AccessTools.Method(typeof(ModSystemSurvivalHandbook), "onComposePage"),
            prefix: new HarmonyMethod(typeof(HandbookTutorialButton), nameof(Add)));
        harmony.Patch(AccessTools.Method(typeof(ModSystemTutorial), "GetPageText"),
            prefix: new HarmonyMethod(typeof(HandbookTutorialButton), nameof(PagePrefix)),
            postfix: new HarmonyMethod(typeof(HandbookTutorialButton), nameof(PagePostfix)));
        harmony.Patch(AccessTools.Method(typeof(ModSystemTutorial), "ModSystemTutorial_OnInitCustomPages"),
            postfix: new HarmonyMethod(typeof(HandbookTutorialButton), nameof(Titles)));
    }
    private static void Titles(List<GuiHandbookPage> __0)
    {
        foreach (var page in __0.OfType<GuiHandbookTutorialPage>()) current?.client.Courses?.SetTitle(page);
    }
    [System.Runtime.CompilerServices.UnsafeAccessor(System.Runtime.CompilerServices.UnsafeAccessorKind.Field, Name = "currentTutorialInst")]
    private static extern ref ITutorial Current(ModSystemTutorial system);
    private static bool PagePrefix(ModSystemTutorial __instance, string pagecode, out ITutorial __state)
    {
        __state = Current(__instance);
        if (!pagecode.StartsWith("tutorial-") || !__instance.Tutorials.TryGetValue(pagecode["tutorial-".Length..], out var requested)) return true;
        if (!ReferenceEquals(requested, __state)) requested.Load();
        Current(__instance) = requested;
        return true;
    }
    private static void PagePostfix(ModSystemTutorial __instance, string pagecode, ITutorial __state)
    {
        if (pagecode.StartsWith("tutorial-") && __instance.Tutorials.ContainsKey(pagecode["tutorial-".Length..]))
            Current(__instance) = __state;
    }
    private static void Add(GuiHandbookPage __0, GuiComposer __1)
    {
        var client = current?.client;
        string code = client?.Courses?.ForPage(__0)?.Course.Code;
        if (code == null && client?.Courses?.IsFirstStepsPage(__0) == true) code = "firststeps";
        if (code == null) return;
        string label = client.T(client.IsActive(code) ? "tutorial-active" : "start-tutorial");
        var clip = Clip(__1).FlatCopy();
        __1.EndClip().AddToggleButton(label, CairoFont.WhiteDetailText(), _ =>
        {
            client.Api.Event.EnqueueMainThreadTask(() => client.StartCourse(code), "seraphguide-start-tutorial");
        }, ElementBounds.Fixed(260, -5, 100, 22), "seraphguide-start-tutorial").BeginClip(clip);
        __1.GetToggleButton("seraphguide-start-tutorial").Toggleable = false;
    }
    [System.Runtime.CompilerServices.UnsafeAccessor(System.Runtime.CompilerServices.UnsafeAccessorKind.Field, Name = "InsideClipBounds")]
    private static extern ref ElementBounds Clip(GuiComposer composer);
}

internal sealed record Workshop(string Mod, string Chapter, string Title, string[] Pages, SceneStep[] Steps);
internal sealed record SceneStep(string Text, string Base, string Part = null, string Motion = "show", string Result = null, string[] Props = null, string Layout = null);

internal sealed class TutorialProtection : IDisposable
{
    internal readonly GuideClient client;
    private readonly Harmony patches = new("seraphguide.handbook");
    private static TutorialProtection current;
    internal TutorialProtection(GuideClient client)
    {
        this.client = client;
        current = this;
        HandbookTutorialButton.Install(this, patches);
        patches.Patch(AccessTools.Method(typeof(ModSystemTutorial), "StopActiveTutorial"),
            postfix: new HarmonyMethod(typeof(TutorialProtection), nameof(Stopped)));
        foreach (var method in new[] { "DoRender3DOpaque", "DoRender3DOpaqueBatched", "DoRender2D" })
            patches.Patch(AccessTools.Method(typeof(EntityPlayerShapeRenderer), method),
                prefix: new HarmonyMethod(typeof(TutorialProtection), nameof(RenderPlayer)));
        patches.Patch(AccessTools.Method(typeof(EntityBehaviorNameTag), "OnRenderFrame"),
            prefix: new HarmonyMethod(typeof(TutorialProtection), nameof(RenderName)));
    }
    private static void Stopped() => current?.client.EndProtection();
    private static bool RenderPlayer(EntityPlayer ___entityPlayer) =>
        ___entityPlayer == null || !___entityPlayer.WatchedAttributes.GetBool(BeginnerProtection.HiddenKey)
        || ___entityPlayer == current?.client.Api.World.Player?.Entity;
    private static bool RenderName(EntityBehaviorNameTag __instance) =>
        __instance.entity is not EntityPlayer player || RenderPlayer(player);
    public void Dispose()
    {
        current = null;
        patches.UnpatchAll(patches.Id);
    }
}
