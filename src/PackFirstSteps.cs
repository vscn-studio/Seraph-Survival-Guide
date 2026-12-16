using System.Security.Cryptography;
using System.Text;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.GameContent;

namespace SeraphSurvivalGuide;

internal sealed class PackFirstSteps : FirstStepsTutorial, ITutorial
{
    private readonly string Prefix;
    private bool HasPackage => api.ModLoader?.GetMod("seraphguidepackage") != null;
    private readonly GuideClient client;
    private bool loaded;
    private readonly ICoreClientAPI api;

    public PackFirstSteps(ICoreClientAPI api, GuideClient client = null) : base(api)
    {
        this.api = api;
        Prefix = HasPackage ? "seraphguidepackage:" : "seraphguide:";
        this.client = client;
        pageCode = "seraph-firststeps";
        initTutorialSteps();
    }

    // Keep the official handbook/HUD route. TutorialBase uses its own PageCode for the save filename.
    string ITutorial.PageCode => "tutorial-firststeps";
    bool ITutorial.Complete => steps.All(step => step.Complete);
    internal TutorialStepBase Current => steps.FirstOrDefault(s => !s.Complete);
    internal string ProgressText => steps.Count(s => s.Complete) + " / " + steps.Count;

    internal static string PlayerKey(ICoreClientAPI api)
    {
        var world = api.World;
        if (string.IsNullOrEmpty(world.Player?.PlayerUID) || string.IsNullOrEmpty(world.SavegameIdentifier)) return null;
        var key = Encoding.UTF8.GetBytes(world.SavegameIdentifier + "/" + world.Player.PlayerUID);
        return Convert.ToHexString(SHA256.HashData(key))[..24];
    }

    List<TutorialStepBase> ITutorial.GetTutorialSteps(bool skipOld)
    {
        var visible = GetTutorialSteps(skipOld);
        if (client == null) return visible;
        return visible.Select(step => (TutorialStepBase)new PresentedStep(client, step, skipOld)).ToList();
    }

    void ITutorial.Load()
    {
        if (loaded) return;
        var key = PlayerKey(capi);
        if (key == null) return;
        pageCode = "seraph-" + key;
        Load();
        loaded = true;
    }

    void ITutorial.Restart()
    {
        ((ITutorial)this).Load();
        client?.EndProtection();
        Restart();
    }

    void ITutorial.Skip(int count)
    {
        Skip(Math.Min(count, steps.Count));
        Save();
        if (((ITutorial)this).Complete) client?.EndProtection();
    }

    // Vanilla normally evaluates all steps, including the final torch, on every event.
    bool ITutorial.OnStateUpdate(ActionBoolReturn<TutorialStepBase> update)
    {
        var active = steps.FirstOrDefault(step => !step.Complete);
        bool changed = active != null && OnStateUpdate(step => step == active && update(step));
        if (changed && ((ITutorial)this).Complete) client?.EndProtection();
        return changed;
    }

    private bool HasMod(string id) => HasPackage && api.ModLoader?.GetMod(id) != null;

    protected override void initTutorialSteps()
    {
        base.initTutorialSteps();
        var vanilla = steps.ToDictionary(step => step.text);
        TutorialStepBase Original(int number, string id = null)
        {
            var step = vanilla["tutorial-firststeps-" + number];
            if (id != null) step.text = Prefix + id;
            return step;
        }

        TutorialStepBase Lesson(string id) => id == "next"
            ? TutorialStepBase.LookAt(capi, id, Prefix + id, _ => false)
            : new PracticeStep(capi, id, Prefix + id);
        var full = new List<TutorialStepBase> { Original(1, "move"), Original(2, "cursor"), Original(3, "inventory") };
        if (HasMod("toolsmith"))
        {
            full.AddRange([
                new InventoryStep(capi, "stone", s => s.ItemAttributes?.IsTrue("knappable") == true, 3,
                    s => Blade(s) || Knife(s) || Bundle(s, Blade)),
                new InventoryStep(capi, "sticks", s => Is(s, "stick"), 5, s => Knife(s) || Bundle(s, Blade)),
                new InventoryStep(capi, "blade", Blade, alreadyMade: s => Knife(s) || Bundle(s, Blade)),
                new InventoryStep(capi, "pairknife", s => Bundle(s, Blade) || Knife(s)),
                new InventoryStep(capi, "knife", Knife),
                new InventoryStep(capi, "axehead", AxeHead, alreadyMade: s => Axe(s) || Bundle(s, AxeHead)),
                new InventoryStep(capi, "pairaxe", s => Bundle(s, AxeHead) || Axe(s)),
                new InventoryStep(capi, "axe", Axe)
            ]);
        }
        else
        {
            full.AddRange([Original(4, "stone"), Original(5, "sticks"), Original(6, "blade"),
                Original(7, "vanilla-knife"), Original(11, "vanilla-axe")]);
        }

        if (HasMod("rkncrafting"))
        {
            full.AddRange([
                new InventoryStep(capi, "reeds", s => Is(s, "cattailtops"), 10, Basket),
                new InventoryStep(capi, "surface", Basket, lookingAt: b => b.Block?.Code?.ToString() == "rkncrafting:craftingsurface"),
                new InventoryStep(capi, "basket", Basket)
            ]);
        }
        else
        {
            full.AddRange([Original(8, "vanilla-reeds"), Original(9, "vanilla-basket")]);
        }

        if (HasMod("vsslssmod")) full.Add(Lesson("drink"));

        if (HasMod("loggingmod"))
        {
            full.AddRange([
                new InventoryStep(capi, "trunk", s => Trunk(s.Collectible.Code), alreadyMade: Log,
                    lookingAt: b => Trunk(b.Block?.Code)),
                new InventoryStep(capi, "place", Log, lookingAt: b => Trunk(b.Block?.Code)),
                new InventoryStep(capi, "logs", Log, 2),
                new InventoryStep(capi, "wood", s => s.Collectible is ItemFirewood, 4)
            ]);
        }
        else full.AddRange([Original(12, "vanilla-logs"), Original(13, "vanilla-wood")]);

        full.AddRange([
            new InventoryStep(capi, "food", s => s.Collectible.GetNutritionProperties(capi.World, s, null) != null),
            new InventoryStep(capi, "grass", s => Is(s, "drygrass"), 4),
            Original(15, "pit"), Original(16, "fuel"), Original(18, "ignite"),
            new InventoryStep(capi, "torch", s => s.Collectible is BlockTorch), new InventoryStep(capi, "light", Lit)
        ]);
        if (HasMod("rkncrafting")) full.Insert(full.FindIndex(s => s.text == Prefix + "ignite"),
            new InventoryStep(capi, "starter", s => s.Collectible is ItemFirestarter));
        else full.Insert(full.FindIndex(s => s.text == Prefix + "ignite"), Original(17, "vanilla-starter"));
        if (!HasMod("rkncrafting"))
        {
            var torchStep = full.FindIndex(s => s.text == Prefix + "torch");
            full[torchStep] = Original(19, "vanilla-torch");
        }
        if (HasMod("vsslssmod")) full.AddRange([Lesson("shelter"), Lesson("care")]);
        if (HasMod("vsscsmod")) full.Add(Lesson("community"));
        full.Add(Lesson("next"));
        full.Add(Original(21, "finish"));

        steps.Clear();
        addSteps(full.ToArray());
    }

    internal static bool IsLesson(string id) => id == "next";

    private static bool Is(ItemStack s, string path) => s.Collectible.Code.Domain == "game" && s.Collectible.Code.Path == path;
    private static bool Basket(ItemStack s) => Is(s, "basket-normal-reed");
    private static bool Trunk(AssetLocation code) => code?.Domain == "loggingmod" && code.Path.StartsWith("treetrunk-");
    private static bool Log(ItemStack s) => s.Collectible is BlockLog && s.Collectible.Code.Path.StartsWith("log-placed-");
    private static bool Lit(ItemStack s) => s.Collectible is BlockTorch torch && !torch.IsExtinct;
    private static bool Blade(ItemStack s) => StonePart(s, "knifeblade-");
    private static bool Knife(ItemStack s) => StonePart(s, "knife-generic-");
    private static bool AxeHead(ItemStack s) => StonePart(s, "axehead-");
    private static bool Axe(ItemStack s) => StonePart(s, "axe-");

    private static bool StonePart(ItemStack s, string prefix)
    {
        var code = s.Collectible.Code;
        return code.Domain == "game" && code.Path.StartsWith(prefix, StringComparison.Ordinal)
            && code.Path[prefix.Length..] is "flint" or "chert" or "granite" or "andesite" or "basalt" or "obsidian" or "peridotite";
    }

    private bool Bundle(ItemStack s, System.Func<ItemStack, bool> matches)
    {
        if (s.Collectible.Code.Domain != "toolsmith" || s.Collectible.Code.Path != "tinkertoolparts") return false;
        var head = s.Attributes.GetItemstack("tinkeredToolHead");
        return head != null && head.ResolveBlockOrItem(capi.World) && matches(head);
    }
}
