using Vintagestory.API.Server;
using System.Reflection;
using System.Runtime.CompilerServices;
using SeraphSurvivalGuide;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

static void Check(bool success, string message)
{
    if (!success) throw new Exception(message);
}

var gameDir = Environment.GetEnvironmentVariable("SERAPH_GAME_DIR") ?? @"D:\MVL\Release\1.22.7";
var files = new Dictionary<string, JsonObject>();
var player = (TestClient)RuntimeHelpers.GetUninitializedObject(typeof(TestClient));
var items = new Dictionary<int, Item>();
var targets = new List<CollectibleObject>();
var worldId = "world1";
long clientTime = 0;
var firepit = new BlockEntityFirepit();
var blocks = Stub.For<IBlockAccessor>((m, _) => m == "GetBlockEntity" ? firepit : null);
var random = new Random(0);
var world = Stub.For<IClientWorldAccessor>((m, a) => m switch
{
    "get_Rand" => random,
    "get_BlockAccessor" => blocks,
    "get_Player" => player, "get_SavegameIdentifier" => worldId,
    "get_Collectibles" => targets,
    "GetItem" when a[0] is AssetLocation code => targets.OfType<Item>().FirstOrDefault(i => i.Code == code),
    "GetBlock" when a[0] is AssetLocation code => targets.OfType<Block>().FirstOrDefault(b => b.Code == code),
    "GetItem" => items[(int)a[0]], _ => null
});
var textUtil = new TextDrawUtil();
var gui = Stub.For<IGuiAPI>((m, _) => m == "get_Text" ? textUtil : null);
var bindings = new Vintagestory.API.Datastructures.OrderedDictionary<string, HotKey>();
int mouseX = 0, mouseY = 0;
var input = Stub.For<IInputAPI>((m, _) => m switch
{
    "get_HotKeys" => bindings, "get_MouseX" => mouseX, "get_MouseY" => mouseY, _ => null
});
void Bind(string code, GlKeys key, bool shift = false, bool ctrl = false)
{
    bindings.Add(code, new HotKey { Code = code, CurrentMapping = new KeyCombination
        { KeyCode = (int)key, Shift = shift, Ctrl = ctrl } });
}
Bind("walkforward", GlKeys.W);
Bind("walkbackward", GlKeys.S);
Bind("walkleft", GlKeys.A);
Bind("walkright", GlKeys.D);
Bind("jump", GlKeys.Space);
Bind("sneak", GlKeys.ShiftLeft);
Bind("sprint", GlKeys.ControlLeft);
Bind("togglemousecontrol", GlKeys.M);
Bind("inventorydialog", GlKeys.E);
Bind("characterdialog", GlKeys.C);
Bind("handbook", GlKeys.H);
Bind(PracticeStep.Roster, GlKeys.Tab);
Bind("shift", GlKeys.ShiftLeft);
Bind("secondarymouse", (GlKeys)241);
int oldKeys = GuideClient.MappingHash(bindings.ValuesOrdered);
bindings[PracticeStep.Roster].CurrentMapping.KeyCode = (int)GlKeys.R;
Check(oldKeys != GuideClient.MappingHash(bindings.ValuesOrdered), "ordinary hotkey remap detection");
var uiEvents = Stub.For<IClientEventAPI>((m, a) =>
{
    if (m == "EnqueueMainThreadTask") ((Action)a[0])();
    return null;
});
string localChatMessage = null;
var classRegistry = Stub.For<IClassRegistryAPI>((m, _) => null);
var enabledMods = new HashSet<string> { "seraphguidepackage", "toolsmith", "rkncrafting", "loggingmod", "vsslssmod", "vsscsmod" };
var mod = new FakeMod();
var modLoader = Stub.For<IModLoader>((m, a) =>
    m == "GetMod" && enabledMods.Contains((string)a[0]) ? mod : null);
var api = Stub.For<ICoreClientAPI>((m, a) => m switch
{
    "get_ElapsedMilliseconds" => clientTime,
    "ShowChatMessage" => StoreChatMessage((string)a[0]),
    "get_ClassRegistry" => classRegistry,
    "get_ModLoader" => modLoader,
    "get_Event" => uiEvents,
    "get_Input" => input,
    "get_World" => world, "get_Gui" => gui,
    "LoadModConfig" => files.GetValueOrDefault((string)a[0]),
    "StoreModConfig" => files[(string)a[1]] = (JsonObject)a[0], _ => null
});

object StoreChatMessage(string message)
{
    localChatMessage = message;
    return null;
}

var hotbar = new List<ItemStack>();
var bags = new List<ItemStack>();
IInventory Slots(List<ItemStack> stacks) => Stub.For<IInventory>((m, a) => m switch
{
    "get_Count" => stacks.Count, "get_Item" => new DummySlot(stacks[(int)a[0]]), _ => null
});
var bar = Slots(hotbar);
var bag = Slots(bags);
var manager = Stub.For<IPlayerInventoryManager>((m, a) => m == "GetOwnInventory"
    ? (string)a[0] == "hotbar" ? bar : bag : null);
ItemStack Stack(string path, int count = 1)
{
    var item = new Item { Code = new AssetLocation(path), ItemId = items.Count + 1 };
    items.Add(item.Id, item);
    return new ItemStack(item, count);
}
ItemStack Parts(string head)
{
    var bundle = Stack("toolsmith:tinkertoolparts");
    bundle.Attributes.SetItemstack("tinkeredToolHead", Stack(head));
    return bundle;
}

ITutorial tutorial = new PackFirstSteps(api);
if (Array.IndexOf(args, "--old-progress") is int arg && arg >= 0)
{
    files["tutorial-seraph-" + PackFirstSteps.PlayerKey(api) + ".json"] =
        JsonObject.FromJson(File.ReadAllText(args[arg + 1]));
    tutorial.Load();
    Current("reeds");
    Console.WriteLine("PASS  Legacy stone axe progress resumes at reeds");
    files.Clear();
    tutorial = new PackFirstSteps(api);
}
tutorial.Load();
void Current(string id)
{
    var current = tutorial.GetTutorialSteps(true).Single();
    Check(current.text == "seraphguidepackage:" + id, $"Expected {id}, got {current.text}");
}
void Tick(string next, params ItemStack[] stacks)
{
    hotbar.Clear();
    hotbar.AddRange(stacks);
    tutorial.OnStateUpdate(step => step.DoCheckPlayerInventory(manager));
    Current(next);
}

Current("move");
Check(tutorial.PageCode == "tutorial-firststeps", "handbook page");
void Hotkey(string code) => tutorial.OnStateUpdate(step => step.OnHotkeyPressed(code, null));
foreach (string key in new[] { "walkforward", "walkbackward", "walkleft", "walkright", "jump", "sneak", "sprint" })
    Hotkey(key);
Current("cursor");
Hotkey("togglemousecontrol");
Current("inventory");
Hotkey("inventorydialog");
Hotkey("characterdialog");
Current("stone");
var stone = Stack("flint", 3);
stone.Item.Attributes = JsonObject.FromJson("{\"knappable\":true}");
Tick("sticks", stone);
Tick("blade", Stack("stick", 5));
Tick("pairknife", Stack("knifeblade-flint"));
Tick("pairknife", Parts("axehead-flint"));
Tick("knife", Parts("knifeblade-flint"));
Tick("knife", Stack("knife-generic-copper"));
Tick("axehead", Stack("knife-generic-flint"));
Tick("pairaxe", Stack("axehead-granite"));
Tick("axe", Parts("axehead-granite"));
Tick("reeds", Stack("axe-granite"));
Tick("reeds", Stack("cattailtops", 6), Stack("papyrustops", 4));
bags.Add(Stack("cattailtops", 4));
Tick("surface", Stack("cattailtops", 6));
Check(files.Count == 1 && files.Keys.Single().StartsWith("tutorial-seraph-"), "isolated progress");
tutorial = new PackFirstSteps(api);
tutorial.Load();
Current("surface");
tutorial.OnStateUpdate(step => step.OnBlockLookedAt(new BlockSelection
    { Block = new Block { Code = new AssetLocation("rkncrafting:craftingsurface") } }));
Current("basket");
Tick("basket", Stack("basket-normal-papyrus"));
bags.Clear();
bags.Add(Stack("basket-normal-reed"));
Tick("drink");
void AfterFeedback(string current)
{
    Current(current);
    clientTime += 700;
    tutorial.OnStateUpdate(s => s.DoCheckPlayerInventory(manager));
}
string start = "开始饮水", result = "饮用 {0} L；来源：{1}。";
bool Drink(string message) => tutorial.OnStateUpdate(s => ((PracticeStep)s).DrinkMessage(message, start, result));
Check(Drink(start) && ((PracticeStep)tutorial.GetTutorialSteps(true).Single()).Seen("shift"), "green drink gesture");
Check(!Drink("清洗") && !Drink("已取消"), "ignore cancelled drinking");
AfterFeedback("drink");
Current("drink");
Check(Drink("饮用 0.25 L；来源：湖水。"), "accepted drinking");
AfterFeedback("drink");
Current("trunk");
Tick("place", Stack("loggingmod:treetrunk-oak-sm-yes-north"));
tutorial.OnStateUpdate(step => step.OnBlockLookedAt(new BlockSelection
    { Block = new Block { Code = new AssetLocation("loggingmod:treetrunk-oak-sm-yes-east") } }));
Current("logs");
Tick("wood", new ItemStack(new BlockLog { Code = new AssetLocation("log-placed-oak-ud") }, 2));
Tick("food", new ItemStack(new ItemFirewood { Code = new AssetLocation("firewood") }, 4));
var berry = Stack("fruit-blueberry");
berry.Item.NutritionProps = new FoodNutritionProperties();
Tick("grass", berry);
Tick("pit", Stack("drygrass", 4));
void Look(string code) => tutorial.OnStateUpdate(step => step.OnBlockLookedAt(new BlockSelection
    { Block = new BlockFirepit { Code = new AssetLocation(code) } }));
Look("firepit-construct1");
Current("fuel");
Look("firepit-cold");
Current("starter");
Tick("ignite", new ItemStack(new ItemFirestarter { Code = new AssetLocation("firestarter") }));
Look("firepit-cold");
Current("ignite");
firepit.fuelBurnTime = 1;
Look("firepit-lit");
Current("torch");
var torch = new BlockTorch { Code = new AssetLocation("torch-basic-lit-up") };
Tick("light", new ItemStack(torch));
Tick("shelter", new ItemStack(torch));
Hotkey(PracticeStep.Rest);
AfterFeedback("shelter");
Hotkey("characterdialog");
AfterFeedback("care");
Hotkey(PracticeStep.Roster);
AfterFeedback("community");
Current("community");
Check(tutorial.OnStateUpdate(s => ((PracticeStep)s).MenuOpened()), "open civilization menu");
Check(((PracticeStep)tutorial.GetTutorialSteps(true).Single()).Seen(PracticeStep.Roster), "green menu key");
AfterFeedback("community");
foreach (string lesson in new[] { "next" })
{
    Current(lesson);
    Check(PackFirstSteps.IsLesson(lesson), "requires confirm button");
    tutorial.Skip(1);
}
Current("finish");
tutorial.OnStateUpdate(step => step.OnBlockPlaced(null, torch, new ItemStack(torch)));
Check(tutorial.Complete && tutorial.Progress == 1, "complete");
foreach (var locale in new[] { "zh-cn", "en" })
{
    var lang = JsonObject.FromJson(File.ReadAllText($"package/assets/seraphguidepackage/lang/{locale}.json"));
    foreach (var step in tutorial.GetTutorialSteps(false))
        Check(lang[step.text.Split(':')[1]].Exists, "missing " + step.text);
}
worldId = "world2";
tutorial = new PackFirstSteps(api);
tutorial.Load();
Current("move");
tutorial.Skip(4);
tutorial.Restart();
Current("move");
Check(files.Count == 2, "independent worlds");
Console.WriteLine("PASS  Official tutorial API, inventory progression, reload, restart, localization and world isolation");

var chapters = Newtonsoft.Json.JsonConvert.DeserializeObject<Chapter[]>(
    File.ReadAllText("package/assets/seraphguidepackage/config/chapters.json"));
Check(chapters.Length == 25 && chapters.SelectMany(c => c.Mods).Distinct().Count() >= 137, "chapter coverage");
Check(chapters.SelectMany(c => c.Recipes).Distinct().Count() == 38, "recipe coverage");
var languages = new[] { "zh-cn", "en" }.Select(locale =>
    JsonObject.FromJson(File.ReadAllText($"package/assets/seraphguidepackage/lang/{locale}.json"))).ToArray();
foreach (var chapter in chapters)
    foreach (var lang in languages)
        Check(lang["chapter-" + chapter.Id].Exists && lang["body-" + chapter.Id].Exists, chapter.Id);
var workshops = Newtonsoft.Json.JsonConvert.DeserializeObject<Workshop[]>(
    File.ReadAllText("package/assets/seraphguidepackage/config/seraphguide/workshops.json"));
Check(workshops.Length > 0 && workshops.Select(w => w.Title).Distinct().Count() == workshops.Length, "workshop ids");
foreach (var w in workshops)
{
    Check(chapters.Any(c => c.Id == w.Chapter), w.Title);
    foreach (var lang in languages)
        foreach (var key in w.Steps.Select(st => st.Text).Append(w.Title))
            Check(lang[key.Split(':')[1]].Exists, key);
    foreach (var st in w.Steps)
    {
        Check(!string.IsNullOrWhiteSpace(st.Layout), "missing stage layout " + st.Text);
    }
}
Console.WriteLine($"PASS  {workshops.Length} workshop records and both languages");
foreach (var lang in languages)
    foreach (var key in new[] { "start-tutorial", "tutorial-active", "lessons", "community-menu",
        "goal-have", "goal-place", "goal-hold", "goal-look", "goal-key", "missing-target", "grid", "variant" })
        Check(lang[key].Exists, "missing tutorial language " + key);
var tracked = Stack("test:tutorial-output", 2);
var buildSteps = new TutorialStepBase[]
{
    new GoalStep(api, new Goal("have", tracked.Collectible.Code.ToString(), 2), 0, "seraphguidepackage"),
    new GoalStep(api, new Goal("place", "test:tutorial-block"), 1, "seraphguidepackage")
};
var monitored = new FieldTutorial(api, null,
    new Course("test-workbench", "tools", "test", [], [new Goal("have", tracked.Collectible.Code.ToString(), 2),
        new Goal("place", "test:tutorial-block")]), "Workbench", buildSteps);
((ITutorial)monitored).Load();
hotbar.Clear();
bags.Clear();
bags.Add(tracked);
Check(((ITutorial)monitored).OnStateUpdate(step => step.DoCheckPlayerInventory(manager)) &&
    monitored.Current == buildSteps[1], "tutorial inventory quantity advances to placement goal");
var placed = new Block { Code = new AssetLocation("test:tutorial-block") };
Check(((ITutorial)monitored).OnStateUpdate(step => step.OnBlockPlaced(null, placed, null)) &&
    monitored.Complete, "tutorial placement goal completes course");
Console.WriteLine("PASS  Handbook courses track inventory and placed-block goals");
tutorial.Skip(99);
Check(tutorial.Complete && tutorial.GetTutorialSteps(false).Count == 32, "single first steps");
foreach (var step in tutorial.GetTutorialSteps(false))
{
    string id = step.text.Split(':')[1];
    Check(languages.All(lang => lang[id].Exists), "translation " + id);
    Check(chapters.Any(c => "seraph-" + c.Id == GuideBook.ForStep(id)), "missing chapter " + id);
}
var readyTicks = 3;
Check(!GuideClient.Ready([new NamingWindow(api)], ref readyTicks) && readyTicks == 0, "wait for naming");
for (int tick = 1; tick <= 4; tick++)
    Check(GuideClient.Ready([], ref readyTicks) == (tick == 4), "direct startup timing");
Check(typeof(ModSystemTutorial).GetMethod("StopActiveTutorial", BindingFlags.NonPublic | BindingFlags.Instance,
    null, Type.EmptyTypes, null)?.ReturnType == typeof(void), "game Stop Tutorial button API");
var basketRecipe = new GridRecipe { Output = new CraftingRecipeIngredient { ResolvedItemStack = Stack("basket-normal-reed") },
    ResolvedIngredients = [new CraftingRecipeIngredient { Code = new AssetLocation("cattailtops"), Quantity = 2 }] };
Check(GuideContent.FindRecipes([basketRecipe], "game:basket-normal-reed").Single() == basketRecipe, "native recipe");
basketRecipe.Enabled = false;
Check(GuideContent.FindRecipes([basketRecipe], "game:basket-normal-reed").Length == 0, "disabled recipe");
Console.WriteLine("PASS  Single course, isolated saves, chapter coverage, scaled key spacing and recipe selection");
var heldTools = new List<CraftingRecipeIngredient>();
var tool = new CraftingRecipeIngredient();
var reed = new CraftingRecipeIngredient { Quantity = 2 };
var rkn = new GridRecipe { Width = 3, Height = 3,
    ResolvedIngredients = [tool, null, tool, reed, null, reed, reed, reed, reed] };
var slots = WorkshopScene.GridSlots(rkn, item => item == tool, heldTools);
Check(heldTools.Count == 2 && slots.Count == 5 && slots.Sum(x => x.Ingredient.Quantity) == 10 &&
    slots[0].Z == -1 && slots[1].X == 1 && slots[3].Z == 0, "RKN tools and slots");
foreach (var (mode, path, recipe) in new (string, string, LayeredVoxelRecipe)[] {
    ("knap","knapping/flint-hatchet",new KnappingRecipe()),
    ("knap","knapping/flint-knife",new KnappingRecipe()),
    ("clay","clayforming/bowl",new ClayFormingRecipe()),
    ("forge","smithing/plate",new SmithingRecipe()) })
{
    var source = File.ReadAllText(Path.Combine(gameDir, "assets", "survival", "recipes", path + ".json"));
    recipe.Pattern = Newtonsoft.Json.Linq.JObject.Parse(source)["pattern"].ToObject<string[][]>();
    recipe.GenVoxels();
    var atlasPos = new TextureAtlasPosition { atlasTextureId = 7, x1=.125f, y1=.25f };
    var atlas = Stub.For<IBlockTextureAtlasAPI>((method,_)=> method switch
    {
        "get_Size" => new Vintagestory.API.MathTools.Size2i(2048,2048),
        "get_SubPixelPaddingX" or "get_SubPixelPaddingY" => 0f,
        "GetPosition" => atlasPos,
        _ => null
    });
    var materialWorld = Stub.For<IClientWorldAccessor>((method,_)=>method=="GetBlock" ? new Block() : null);
    var materialApi = Stub.For<ICoreClientAPI>((method,_)=>method switch
    {
        "get_BlockTextureAtlas" => atlas,
        "get_World" => materialWorld,
        _ => null
    });
    using var preview = new FormingPreview(mode, recipe.Voxels, atlasPos);
    if (mode=="forge")
    {
        var metal = new Item { Code = new AssetLocation("workitem-copper") };
        metal.VariantStrict["metal"]="copper";
        typeof(FormingPreview).GetField("metal",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(preview,new ItemStack(metal));
    }
    foreach (int i in new[]{0,preview.Count/2,preview.Count-1})
    {
        var frame=preview.FrameAt(i);
        var mesh=(MeshData)typeof(FormingPreview).GetMethod("Geometry",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(preview,[materialApi,frame]);
        Check(mesh.VerticesCount==24*frame.Cells.Length && mesh.TextureIds[0]==7 && mesh.TextureIndicesCount>0,mode+" world surface");
        float bottom=Enumerable.Range(0,mesh.VerticesCount).Min(k=>mesh.xyz[3*k+1]);
        Check(Math.Abs(bottom+preview.BaseOffset)<.0001f,mode+" workpiece grounded");
    }
    Console.WriteLine($"{mode}: {preview.Count} states");
    int initial = mode switch { "clay" => 64, "forge" => 84, _ => 100 };
    Check(preview.FrameAt(0).Cells.Length == initial, mode + " initial volume");
    for (int i = 1; i < preview.Count; i++)
    {
        var prev = preview.FrameAt(i-1).Cells;
        var frame = preview.FrameAt(i);
        int delta = frame.Cells.Length - prev.Length;
        Check(frame.Action switch
        {
            "add" => delta == 1 && frame.Cells.Except(prev).Single() == frame.Contact,
            "remove" or "split" => delta < 0 && prev.Contains(frame.Contact) && !frame.Cells.Contains(frame.Contact),
            "hit" => delta == 0 && prev.Contains(frame.Contact),
            _ => delta == 0 && prev.Except(frame.Cells).Single() == frame.Contact
        }, mode + " operation " + i);
    }
    using (var timeline = new WorkshopScene(api))
    {
        typeof(WorkshopScene).GetField("step", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(timeline, new SceneStep("test","game:flint",Motion:mode));
        typeof(WorkshopScene).GetField("forming", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(timeline, preview);
        float t = 0;
        for (int i=1;i<preview.Count;i++) Check(timeline.Stroke(t = timeline.Seek(t,1)).Index == i, mode+" forward seek "+i);
        for (int i=preview.Count-2;i>=0;i--) Check(timeline.Stroke(t = timeline.Seek(t,-1)).Index == i, mode+" reverse seek "+i);
    }
    var final = preview.At(1).Cells;
    Check(preview.At(0).Cells.Length != final.Length && final.Length == recipe.Voxels.Cast<bool>().Count(b => b)
        && final.All(v => recipe.Voxels[v.X,v.Y,v.Z]), path + " voxel mask");
}
Console.WriteLine("PASS  RKN hand tools, quantities and four real game voxel recipes");
var shape = Newtonsoft.Json.JsonConvert.DeserializeObject<Shape>(File.ReadAllText(
    Path.Combine(gameDir, "assets", "game", "shapes", "entity", "humanoid", "seraph.json")));
shape.InitForAnimations(Stub.For<ILogger>((_, _) => null), "test");
var rig = new ClientAnimator(() => 1d, shape.Animations, shape.Elements, shape.JointsById);
var bones = rig.Matrices.ToArray();
foreach (var m in new[] { "work", "knap", "forge", "split", "pair", "feed", "show" })
{
    var actor = new WorkshopActor(rig, m);
    actor.Pose(.1f);
    var handStart = actor.Hand(false);
    actor.Pose(.65f);
    var handEnd = actor.Hand(false);

    Check(handStart != handEnd && actor.Bones.All(float.IsFinite), "actor motion " + m);
    actor.Pose(.1f);
    Check(handStart == actor.Hand(false) && actor.Hand(true) != handStart, "deterministic hand pose " + m);
    Check(actor.Bytes <= actor.Bones.Length * sizeof(float) && bones.SequenceEqual(rig.Matrices), "isolated animator");
}
Console.WriteLine("PASS  Seven scrubbed Seraph poses, hand sockets and original player animation isolation");
var originalLanguages = new[] { "zh-cn", "zh-tw", "en" }.ToDictionary(code => code,
    code => Lang.AvailableLanguages.GetValueOrDefault(code));
var originalLocale = Lang.CurrentLocale;
try
{
    var simplified = new TranslationService("zh-cn", null);
    var traditional = new TranslationService("zh-tw", null, lbBehavior: EnumLinebreakBehavior.Default);
    var english = new TranslationService("en", null);
    Lang.AvailableLanguages["zh-cn"] = simplified;
    Lang.AvailableLanguages["zh-tw"] = traditional;
    Lang.AvailableLanguages["en"] = english;
    using (var layout = new ChineseTextLayout())
    {
        layout.Apply();
        layout.Apply();
        Check(simplified.LineBreakBehavior == EnumLinebreakBehavior.AfterCharacter &&
            traditional.LineBreakBehavior == EnumLinebreakBehavior.AfterCharacter, "Chinese character wrapping");
        Check(english.LineBreakBehavior == EnumLinebreakBehavior.AfterWord, "keep English word wrapping");
    }
    Check(simplified.LineBreakBehavior == EnumLinebreakBehavior.AfterWord &&
        traditional.LineBreakBehavior == EnumLinebreakBehavior.Default, "restore original line breaking");

    if (args.Contains("--layout"))
    {
        Lang.ChangeLanguage("zh-cn");
        Lang.AvailableLanguages["zh-cn"] = Stub.For<ITranslationService>((method, a) => method switch
        {
            "HasTranslation" => true,
            "Get" => string.Format(languages[0][((string)a[0]).Split(':').Last()].AsString(), (object[])a[1]),
            "get_LineBreakBehavior" => EnumLinebreakBehavior.AfterCharacter,
            _ => throw new NotSupportedException(method)
        });
        RuntimeEnv.GUIScale = 1;
        var font = CairoFont.WhiteSmallText().WithFont("Microsoft YaHei");
        var drain = workshops.SelectMany(w => w.Steps).Single(s => s.Layout == "filter-0");
        var hold = new GoalStep(api, new Goal("hold", drain.Part, Hint: drain.Text), 0, "seraphguidepackage");
        var unavailable = hold.GetText(font);
        Check(unavailable.OfType<RichTextComponent>().Any(t => t.DisplayText.Contains("目标不可用")) &&
            !unavailable.OfType<ItemstackComponentBase>().Any(), "no fabricated item before registration");
        foreach (var part in unavailable) part.Dispose();
        var pot = new Block { Code = new AssetLocation("vsslssmod:drainpot") };
        targets.AddRange([new Item { Code = pot.Code, IsMissing = true }, pot, tracked.Collectible]);
        void CheckIcon(GoalStep step, CollectibleObject expected)
        {
            var parts = step.GetText(font);
            var icon = parts.OfType<SlideshowItemstackTextComponent>().Single();
            Check(icon.Itemstacks.Single().Collectible == expected && icon.Float == EnumFloat.Inline &&
                !parts.OfType<RichTextComponent>().Any(t => t.DisplayText.Contains(expected.Code.Domain + ":")),
                "native inline tutorial icon for " + expected.Code);
            foreach (var part in parts) part.Dispose();
        }
        CheckIcon(hold, pot);
        CheckIcon(new GoalStep(api, new Goal("look", "vsslssmod:drain*"), 0, "seraphguidepackage"), pot);
        CheckIcon((GoalStep)buildSteps[0], tracked.Collectible);
        var key = new GoalStep(api, new Goal("key", PracticeStep.Roster), 0, "seraphguidepackage");
        var keyParts = key.GetText(font);
        Check(keyParts.OfType<HotkeyComponent>().Count() == 1, "tutorial hotkey remains a keycap");
        foreach (var part in keyParts) part.Dispose();
        Console.WriteLine("PASS  Tutorial target icons, delayed registration, variants and hotkeys");
    }
}
finally
{
    Lang.ChangeLanguage(originalLocale);
    foreach (var (code, language) in originalLanguages)
        if (language == null) Lang.AvailableLanguages.Remove(code);
        else Lang.AvailableLanguages[code] = language;
}
Console.WriteLine("PASS  Chinese language wrapping, English isolation and disposal");
if (args.Contains("--layout"))
    LayoutChecks.Run(api, Stack("cattailtops", 2), Stack("basket-normal-reed"), (x, y) => { mouseX = x; mouseY = y; });

enabledMods.Clear();
worldId = "world3";
tutorial = new PackFirstSteps(api);
tutorial.Load();
((ITutorial)tutorial).Skip(99);
var vanillaSteps = tutorial.GetTutorialSteps(false).Select(step => step.text.Split(':')[1]).ToArray();
Check(vanillaSteps.Length == 22 && vanillaSteps.Contains("vanilla-knife") &&
    vanillaSteps.Contains("vanilla-axe") && vanillaSteps.Contains("vanilla-basket") &&
    vanillaSteps.Contains("vanilla-logs") && vanillaSteps.Contains("vanilla-starter") &&
    !vanillaSteps.Contains("pairknife") && !vanillaSteps.Contains("surface") &&
    !vanillaSteps.Contains("trunk") && !vanillaSteps.Contains("drink"), "vanilla-only tutorial fallback");
var packChapters = chapters.Where(chapter => GuideBook.IsRelevant(chapter, enabledMods.Contains)).ToArray();
Check(packChapters.Length == 6 && packChapters.Any(chapter => chapter.Id == "tools") &&
    packChapters.Any(chapter => chapter.Id == "craft"), "optional chapter filtering");
foreach (string id in new[] { "vanilla-knife", "vanilla-axe", "vanilla-reeds", "vanilla-basket",
    "vanilla-logs", "vanilla-wood", "vanilla-starter", "vanilla-torch" })
    Check(languages.All(lang => lang[id].Exists), "missing optional-mod fallback text " + id);
enabledMods.UnionWith(["toolsmith", "rkncrafting", "loggingmod", "vsslssmod", "vsscsmod"]);
Console.WriteLine("PASS  Core-only installation and optional-mod course fallbacks");

GuideSystem.ShowClientWelcome(api);
Check(localChatMessage?.Contains("手册。<br><a href=\"handbook://tab-tutorial\">") == true &&
    localChatMessage.Contains("查看教程</a><br><a href=\"handbook://seraph-quickstart\">"),
    "client welcome chat links have separate lines");
var modInfo = JsonObject.FromJson(File.ReadAllText("modinfo.json"));
var package = JsonObject.FromJson(File.ReadAllText("package/modinfo.json"));
Check(modInfo["modid"].AsString() == "seraphguide" && package["modid"].AsString() == "seraphguidepackage"
    && package["dependencies"]["seraphguide"].AsString() == "1.0.6", "mod IDs and dependency");
foreach (var info in new[] { modInfo, package })
    Check(info["side"].AsString() == "Universal" && info["requiredOnClient"].AsBool()
        && info["requiredOnServer"].AsBool() && info["version"].AsString() == "1.0.6", "universal metadata");
foreach (var locale in new[] { "zh-cn", "en" })
{
    var lang = JsonObject.FromJson(File.ReadAllText($"assets/seraphguide/lang/{locale}.json"));
    var packageLang = JsonObject.FromJson(File.ReadAllText($"package/assets/seraphguidepackage/lang/{locale}.json"));
    Check(lang["protection"].AsString() == packageLang["protection"].AsString(),
        "pack and standalone protection notices must match " + locale);
    foreach (var id in vanillaSteps) Check(lang[id].Exists, "missing base " + id);
}
Console.WriteLine("PASS  Both universal manifests, package dependency and core-only translations");
using (var hooks = new TutorialProtection(null)) { }
Console.WriteLine("PASS  Tutorial HUD protection patches install and unload");
long elapsed = 1000;
Action<float> expire = null;
PlayerDelegate disconnect = null;
PlayerDelegate join = null;
TestBlockAccessDelegate access = null;
OnInteractDelegate interact = null;
var events = Stub.For<IServerEventAPI>((name, values) =>
{
    if (name == "add_PlayerJoin") join += (PlayerDelegate)values[0];
    if (name == "remove_PlayerJoin") join -= (PlayerDelegate)values[0];
    if (name == "add_PlayerDisconnect") disconnect += (PlayerDelegate)values[0];
    if (name == "remove_PlayerDisconnect") disconnect -= (PlayerDelegate)values[0];
    if (name == "add_OnTestBlockAccess") access += (TestBlockAccessDelegate)values[0];
    if (name == "remove_OnTestBlockAccess") access -= (TestBlockAccessDelegate)values[0];
    if (name == "add_OnPlayerInteractEntity") interact += (OnInteractDelegate)values[0];
    if (name == "remove_OnPlayerInteractEntity") interact -= (OnInteractDelegate)values[0];
    if (name != "RegisterGameTickListener") return null;
    expire = (Action<float>)values[0];
    return 1L;
});
BlockEntity storage = new BlockEntityGenericTypedContainer();
var serverBlocks = Stub.For<IBlockAccessor>((m, _) => m == "GetBlockEntity" ? storage : null);
var serverWorld = Stub.For<IServerWorldAccessor>((name, _) => name switch
{
    "get_ElapsedMilliseconds" => elapsed, "get_BlockAccessor" => serverBlocks, _ => null
});
var config = new GuideConfig();
int closedDialogs = 0;
var network = Stub.For<IServerNetworkAPI>((name, values) =>
{
    if (name == "SendBlockEntityPacket" && (int)values[2] == (int)EnumBlockEntityPacketId.Close) closedDialogs++;
    return null;
});
var server = Stub.For<ICoreServerAPI>((name, _) => name switch
{
    "get_Event" => events, "get_World" => serverWorld, "get_Network" => network, "LoadModConfig" => config, _ => null
});
var used = new HashSet<string>();
IServerPlayer User(string uid, EntityPlayer entity)
{
    var stub = (TestServerPlayer)RuntimeHelpers.GetUninitializedObject(typeof(TestServerPlayer));
    stub.Init(uid, entity, used);
    return stub;
}
var one = new EntityPlayer { Alive = true };
var two = new EntityPlayer { Alive = true };
var first = User("abc", one);
var second = User("def", two);
var begin = new TutorialSignal { Active = true, Begin = true };
var renew = new TutorialSignal { Active = true };
var end = new TutorialSignal();
using (var guard = new BeginnerProtection(server))
{
    guard.Receive(first, renew);
    Check(BeginnerProtection.AllowDetection(one), "heartbeat cannot start");
    guard.Receive(first, begin);
    Check(!BeginnerProtection.AllowDetection(one) && BeginnerProtection.AllowDetection(two), "per player concealment");
    Check(one.WatchedAttributes.GetBool(BeginnerProtection.HiddenKey), "remote concealment");
    Check(!one.ShouldReceiveDamage(new DamageSource(), 10) &&
        BeginnerProtection.AllowDamage(one, new DamageSource { Type = EnumDamageType.Heal }), "damage blocked, healing allowed");
    guard.Receive(first, end);
    guard.Receive(first, begin);
    Check(BeginnerProtection.AllowDetection(one) && !one.WatchedAttributes.GetBool(BeginnerProtection.HiddenKey), "only once");
    guard.Receive(second, begin);
    elapsed += 15000;
    guard.Receive(second, renew);
    Check(!BeginnerProtection.AllowDetection(two), "renewal");
    elapsed += 21000;
    guard.Receive(second, renew);
    Check(BeginnerProtection.AllowDetection(two), "expired session");

    var trainee = new EntityPlayer { Alive = true, World = serverWorld };
    var third = User("third", trainee);
    var selection = new BlockSelection { Position = new BlockPos(0, 0, 0, 0) };
    var chest = new InventoryGeneric(1, "chest-test", null) { Pos = selection.Position };
    var hotbarInventory = new Vintagestory.Common.InventoryPlayerHotbar("hotbar", "third", null);
    var opened = new List<IInventory> { hotbarInventory, chest };
    ((TestServerPlayer)third).InventoryManager = Stub.For<IPlayerInventoryManager>((m, a) => m switch
    {
        "get_OpenedInventories" => opened,
        "CloseInventory" => opened.Remove((IInventory)a[0]),
        _ => null
    });
    EnumWorldAccessResponse Access(IPlayer user, EnumBlockAccessFlags flags,
        EnumWorldAccessResponse response = EnumWorldAccessResponse.Granted)
    {
        string claimant = null;
        return access(user, selection, flags, ref claimant, response);
    }
    EnumHandling Attack(IPlayer user, EnumInteractMode mode = EnumInteractMode.Attack)
    {
        var handling = EnumHandling.PassThrough;
        interact(one, user, null, null, (int)mode, ref handling);
        return handling;
    }
    long started = elapsed;
    guard.Receive(third, begin);
    int Seconds() => trainee.WatchedAttributes.GetInt(BeginnerProtection.SecondsKey);
    Check(Seconds() == 1800, "initial 30 minute protection");
    Check(opened.SequenceEqual([hotbarInventory]) && closedDialogs == 1, "close existing chest on server and client");
    Check(chest.Open(third) == null && !chest.CanPlayerAccess(third, trainee.Pos) && hotbarInventory.CanPlayerAccess(third, trainee.Pos),
        "block existing chest access while retaining the hotbar");
    foreach (var container in new BlockEntity[] { storage, new BlockEntityGenericContainer(), new BlockEntityLabeledChest(),
        new BlockEntityBarrel(), new BlockEntityCrate() })
    {
        storage = container;
        Check(Access(third, EnumBlockAccessFlags.Use) == EnumWorldAccessResponse.DeniedByMod &&
            Access(third, EnumBlockAccessFlags.BuildOrBreak) == EnumWorldAccessResponse.DeniedByMod &&
            Access(third, EnumBlockAccessFlags.Traverse) == EnumWorldAccessResponse.Granted &&
            Access(first, EnumBlockAccessFlags.Use) == EnumWorldAccessResponse.Granted &&
            Access(third, EnumBlockAccessFlags.Use, EnumWorldAccessResponse.LandClaimed) == EnumWorldAccessResponse.LandClaimed,
            "protected storage access " + storage.GetType().Name);
        // Uninitialized block entities would throw if a denied network packet reached the handler.
        if (storage is not BlockEntityCrate)
        {
            storage.OnReceivedClientPacket(third, (int)EnumBlockEntityPacketId.Open, []);
            storage.OnReceivedClientPacket(third, 1, []);
        }
    }
    storage = firepit;
    Check(Access(third, EnumBlockAccessFlags.Use) == EnumWorldAccessResponse.Granted &&
        chest.CanPlayerAccess(third, trainee.Pos), "tutorial firepit remains usable");
    storage = new BlockEntityCrate();
    Check(Attack(third) == EnumHandling.PreventSubsequent && Attack(first) == EnumHandling.PassThrough &&
        Attack(third, EnumInteractMode.Interact) == EnumHandling.PassThrough, "only protected attacks blocked");
    Check(!one.ReceiveDamage(new DamageSource { SourceEntity = trainee }, 1) &&
        !two.ReceiveDamage(new DamageSource { CauseEntity = trainee }, 1), "melee and projectile damage blocked");
    for (int seconds = 5; seconds < 1800; seconds += 5)
    {
        elapsed = started + seconds * 1000;
        guard.Receive(third, renew);
        if (seconds == 900) guard.Receive(third, begin);
        expire(1);
        Check(Seconds() == 1800 - seconds, "heartbeat never extends the deadline");
    }
    elapsed = started + 1_799_999;
    expire(1);
    Check(Seconds() == 1 && !BeginnerProtection.AllowDetection(trainee), "last protected second");
    elapsed++;
    Check(BeginnerProtection.AllowDetection(trainee) && BeginnerProtection.AllowDamage(trainee, new DamageSource()) &&
        Attack(third) == EnumHandling.PassThrough && Access(third, EnumBlockAccessFlags.Use) == EnumWorldAccessResponse.Granted &&
        chest.CanPlayerAccess(third, trainee.Pos), "protection and restrictions end at the deadline before the next tick");
    expire(1);
    guard.Receive(third, renew);
    guard.Receive(third, begin);
    Check(Seconds() == 0 && !trainee.WatchedAttributes.GetBool(BeginnerProtection.HiddenKey) &&
        BeginnerProtection.AllowDetection(trainee), "expiry clears markers and cannot be refreshed");

    var reconnecting = User("returning", one);
    guard.Receive(reconnecting, begin);
    disconnect(reconnecting);
    Check(BeginnerProtection.AllowDetection(one) && one.WatchedAttributes.GetInt(BeginnerProtection.SecondsKey) == 0,
        "disconnect ends protection");
    var returning = User("returning", two);
    two.WatchedAttributes.SetBool(BeginnerProtection.HiddenKey, true);
    two.WatchedAttributes.SetInt(BeginnerProtection.SecondsKey, 1234);
    join(returning);
    guard.Receive(returning, begin);
    Check(BeginnerProtection.AllowDetection(two) && !two.WatchedAttributes.GetBool(BeginnerProtection.HiddenKey) &&
        two.WatchedAttributes.GetInt(BeginnerProtection.SecondsKey) == 0, "rejoining clears stale state and cannot reset the timer");
}
Check(access == null && interact == null && disconnect == null && join == null, "server restrictions unsubscribed");
using (var guard = new BeginnerProtection(server))
{
    guard.Receive(User("abc", two), begin);
    Check(BeginnerProtection.AllowDetection(two), "persistent UID marker");
}
config.BeginnerProtection = false;
using (var guard = new BeginnerProtection(server))
{
    guard.Receive(User("xyz", two), begin);
    Check(BeginnerProtection.AllowDetection(two), "disabled protection");
}
Console.WriteLine("PASS  30-minute cap, heartbeat, reconnect, visibility, combat, storage and config");

if (args.Contains("--gl")) RenderCheck.Run(gameDir, Check);

sealed class NamingWindow(ICoreClientAPI api) : GuiDialog(api)
{
    public override string ToggleKeyCombinationCode => null;
    public override bool CaptureAllInputs() => true;
}

sealed class TestServerPlayer : Vintagestory.Server.ServerPlayer, IServerPlayer
{
    private TestServerPlayer() : base(null, null) { }
    private string uid;
    private EntityPlayer model;
    private HashSet<string> used;
    internal void Init(string id, EntityPlayer player, HashSet<string> markers) => (uid, model, used) = (id, player, markers);
    public override string PlayerUID => uid;
    public new EntityPlayer Entity => model;
    public new IPlayerInventoryManager InventoryManager { get; set; }
    public new byte[] GetModdata(string key) => used.Contains(uid) ? [1] : null;
    public new void SetModdata(string key, byte[] data) => used.Add(uid);
}

sealed class FakeMod : Mod { }

sealed class TestClient : Vintagestory.Client.NoObf.ClientPlayer, IClientPlayer
{
    private TestClient() : base(null) { }
    public new EntityPlayer Entity { get; set; }
    public new string PlayerUID => "tester";
}

public class Stub : DispatchProxy
{
    private System.Func<string, object[], object> handler;
    public static T For<T>(System.Func<string, object[], object> handler) where T : class
    {
        var proxy = Create<T, Stub>();
        ((Stub)(object)proxy).handler = handler;
        return proxy;
    }

    protected override object Invoke(MethodInfo method, object[] args) => handler(method.Name, args);
}





