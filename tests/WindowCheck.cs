#nullable enable
// Adapted from the local VS Insight hidden-context checks.
using SeraphSurvivalGuide;
using Vintagestory.API.Common.Entities;
using System.Runtime.CompilerServices;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.GameContent;
using HarmonyLib;
using static RenderCheck;

internal static class WindowCheck
{
    internal sealed class SampleItem : Item
    {
        public override string GetHeldItemName(ItemStack stack) => "Flint";
        public override int GetMaxDurability(ItemStack stack) => 0;
    }
    sealed class SampleMesh : MeshRef { public override bool Initialized => true; }
    public static void Run(string game, Action<bool, string> check, System.Func<string, object?[], object?> gl)
    {
        int width = 1280, height = 720, mx = 0, my = 0;
        RuntimeEnv.GUIScale = 1;
        var strings = Newtonsoft.Json.JsonConvert.DeserializeObject<Dictionary<string, string>>(File.ReadAllText("assets/seraphguide/lang/en.json"))!;
        var packageStrings = Newtonsoft.Json.JsonConvert.DeserializeObject<Dictionary<string, string>>(
            File.ReadAllText("package/assets/seraphguidepackage/lang/en.json"))!;
        strings["lessons"] = packageStrings["lessons"];
        strings["seraphguidepackage:goal-key"] = packageStrings["goal-key"];
        strings["tutorialstep-numbered"] = "{0}. {1}";
        strings["community"] = "Tap <hk>vsscs-tribe-roster</hk>";
        strings["drink"] = "Hold <hk>shift</hk> + <hk>secondarymouse</hk>";
        ITranslationService Translation(Dictionary<string, string> entries, EnumLinebreakBehavior wrapping) =>
            Mock<ITranslationService>((method, a) =>
            {
                string key = (a.FirstOrDefault() as string ?? "").Replace("seraphguide:", "");
                return method switch
                {
                    "HasTranslation" => true,
                    "Get" or "GetIfExists" => string.Format(entries.GetValueOrDefault(key, key), a.LastOrDefault() as object[] ?? []),
                    "get_LineBreakBehavior" => wrapping,
                    _ => throw new NotSupportedException(method)
                };
            });
        Lang.AvailableLanguages["en"] = Translation(strings, EnumLinebreakBehavior.AfterWord);
        var chinese = Newtonsoft.Json.JsonConvert.DeserializeObject<Dictionary<string, string>>(
            File.ReadAllText("assets/seraphguide/lang/zh-cn.json"))!;
        chinese["tutorialstep-numbered"] = "{0}. {1}";
        Lang.AvailableLanguages["zh-cn"] = Translation(chinese, EnumLinebreakBehavior.AfterCharacter);
        Lang.ChangeLanguage("en");
        ICoreClientAPI api = null!;
        var logger = Mock<ILogger>((method, a) => { if (method == "Error") throw new Exception(string.Join(" ", a), (a.LastOrDefault() as object[])?.FirstOrDefault() as Exception); return null; });
        int visible = 0;
        var sample = new SampleItem { Code = new AssetLocation("game:flint") };
        var played = new List<string>();
        var shape = Newtonsoft.Json.JsonConvert.DeserializeObject<Shape>(File.ReadAllText(
            Path.Combine(game, "assets/game/shapes/entity/humanoid/seraph.json")))!;
        shape.InitForAnimations(logger, "seraph");
        var entity = new EntityPlayer();
        entity.TpAnimManager.Animator = new ClientAnimator(() => 1d, shape.Animations, shape.Elements, shape.JointsById);
        var renderer = (EntityPlayerShapeRenderer)RuntimeHelpers.GetUninitializedObject(typeof(EntityPlayerShapeRenderer));
        var bodyMesh = new MultiTextureMeshRef([new SampleMesh()], [1]);
        AccessTools.Field(typeof(EntityPlayerShapeRenderer), "thirdPersonMeshRef").SetValue(renderer, bodyMesh);
        AccessTools.Property(typeof(Entity), "Properties").SetValue(entity, new EntityProperties
            { Client = new EntityClientProperties([], new()) { Renderer = renderer } });
        var player = (TestClient)RuntimeHelpers.GetUninitializedObject(typeof(TestClient));
        player.Entity = entity;
        int playerDraws = 0, handDraws = 0;
        int worldDraws = 0, entityDraws = 0;
        var handMesh = new MultiTextureMeshRef([new SampleMesh()], [1]);
        object? Draw(object?[] drawArgs)
        {
            if (drawArgs[1]?.ToString()=="tex") worldDraws++;
            if (drawArgs[1]?.ToString()=="entityTex") entityDraws++;
            if (drawArgs[0] == bodyMesh) playerDraws++;
            if (drawArgs[0] == handMesh) handDraws++;
            return gl("RenderMultiTextureMesh", drawArgs);
        }
        var scenes = Newtonsoft.Json.JsonConvert.DeserializeObject<Workshop[]>(File.ReadAllText(
            "package/assets/seraphguidepackage/config/seraphguide/workshops.json"))!.SelectMany(w => w.Steps).ToArray();
        var allModels = scenes.SelectMany(s => new[] {s.Base,s.Part,s.Result}.Concat(s.Props ?? []))
            .Where(code=>code != null).Distinct().Select(code=>(CollectibleObject)new SampleItem
            { Code = new AssetLocation(code!.TrimEnd('*')) }).ToList();
        var recipes = new List<GridRecipe>();
        var worldBlock = new Block { Code=new AssetLocation("test:wide") };
        var worldData = CubeMeshUtil.GetCube();
        for (int i=0;i<6;i++) worldData.AddTextureId(1);
        for (int i=0;i<worldData.VerticesCount;i++)
        {
            worldData.xyz[i*3] *= 3;
            worldData.xyz[i*3+1] += 1;
        }
        var originalVertices = worldData.xyz.ToArray();
        int meshUploads = 0, guiRequests = 0, standardStops = 0;
        var matrices = new Dictionary<string,float[]>();
        var proxyShader=(IShaderProgram)gl("get_CurrentActiveShader",[])!;
        var standard = Mock<IStandardShaderProgram>((name,a)=>
        {
            if (name=="UniformMatrix")
            {
                matrices[(string)a[0]!] = ((float[])a[1]!).ToArray();
                proxyShader.UniformMatrix((string)a[0]!, (float[])a[1]!);
            }
            if (name=="Stop") standardStops++;
            return null;
        });
        var lighting=Mock<IBlockAccessor>((name,_)=>name=="GetLightRGBs"?new Vintagestory.API.MathTools.Vec4f(1,1,1,1):null);
        var world = Mock<IClientWorldAccessor>((method, a) =>
        {
            if (method == "get_Player") return player;
            if (method == "get_BlockAccessor") return lighting;
            if (method == "get_GridRecipes") return recipes;
            if (method == "get_Collectibles") return allModels;
            if (method == "GetItem") return a[0]!.ToString()=="test:wide"?null:sample;
            if (method == "GetBlock") return worldBlock;
            if (method != "LoadSound") return null;
            var sound = (SoundParams)a[0]!;
            return Mock<ILoadedSound>((name, _) =>
            {
                if (name == "Start") played.Add(sound.Location.ToString());
                return name.StartsWith("get_") ? false : null;
            });
        });
        var manager = Mock<ITesselatorManager>((method, a) => method == "GetDefaultBlockMesh" ? worldData : null);
        MultiTextureMeshRef Upload(MeshData data)
        {
            check(data!=worldData && data.xyz!=worldData.xyz,"must upload private meshes");
            meshUploads++;
            return new MultiTextureMeshRef([new SampleMesh()],[1]);
        }
        object? CheckStage(object?[] a)
        {
            int w = (int)(float)a[3]!, h = (int)(float)a[4]!;
            var data = new byte[w * h * 4];
            OpenTK.Graphics.OpenGL.GL.BindTexture(OpenTK.Graphics.OpenGL.TextureTarget.Texture2D, (int)a[0]!);
            OpenTK.Graphics.OpenGL.GL.GetTexImage(OpenTK.Graphics.OpenGL.TextureTarget.Texture2D, 0, OpenTK.Graphics.OpenGL.PixelFormat.Rgba, OpenTK.Graphics.OpenGL.PixelType.UnsignedByte, data);
            if (data.Any(b => b == 255)) visible++;
            return null;
        }
        var render = Mock<IRenderAPI>((method, a) => method switch
        {
            "Render2DTexture" when a.Length >= 6 && a[5] is float z && z == 60 => CheckStage(a),
            "PreparedStandardShader" => standard,
            "GetEngineShader" => proxyShader,
            "UploadMultiTextureMesh" => Upload((MeshData)a[0]!),
            "GetItemStackRenderInfo" when (EnumItemRenderTarget)a[1]! ==EnumItemRenderTarget.Gui => ++guiRequests,
            "GetItemStackRenderInfo" when (EnumItemRenderTarget)a[1]! is EnumItemRenderTarget.HandTp or EnumItemRenderTarget.HandTpOff =>
                new ItemRenderInfo { ModelRef = handMesh, Transform = new ModelTransform() },
            "GetItemStackRenderInfo" => new ItemRenderInfo { ModelRef = new MultiTextureMeshRef([new SampleMesh()], [1]) },
            "RenderMultiTextureMesh" => Draw(a),
            "get_FrameWidth" => width,
            "get_FrameHeight" => height,
            "LoadCairoTexture" => 1,
            "BitmapCreateFromPng" => new BitmapExternal((byte[])a[0]!, ((byte[])a[0]!).Length, logger),
            "get_CurrentActiveShader" or "get_CurrentFrameBuffer" or "set_CurrentFrameBuffer" or "CreateFrameBuffer"
                or "DestroyFrameBuffer" or "GLDeleteTexture" or "GLDepthMask" or "GLEnableDepthTest" or "GLDisableDepthTest"
                or "GlEnableCullFace" or "GlDisableCullFace" or "GlScissorFlag" or "GlViewport"
                or "get_CurrentModelviewMatrix" or "get_CurrentProjectionMatrix" => gl(method, a),
            _ => null
        });
        var dialogs = new List<GuiDialog>();
        var gui = Mock<IGuiAPI>((method, a) =>
        {
            switch (method)
            {
                case "get_OpenedGuis":
                case "get_LoadedGuis": return dialogs;
                case "get_Text": return new TextDrawUtil();
                case "RequestFocus": ((GuiDialog)a[0]!).Focus(); return null;
                case "CreateCompo":
                    var root = (ElementBounds)a[1]!;
                    var screen = ElementBounds.Fixed(0, 0, width / RuntimeEnv.GUIScale, height / RuntimeEnv.GUIScale);
                    screen.ParentBounds = ElementBounds.Empty;
                    screen.CalcWorldBounds();
                    root.ParentBounds = screen;
                    return Activator.CreateInstance(typeof(GuiComposer), System.Reflection.BindingFlags.NonPublic |
                        System.Reflection.BindingFlags.Instance, null, [api, root, (string)a[0]!], null);
                case "LoadCairoTexture": return 1;
                case "get_Icons": return new IconUtil(api);
                case "get_TextTexture": return new TextTextureUtil(api);
                default: return null;
            }
        });
        var bindings = new Vintagestory.API.Datastructures.OrderedDictionary<string,HotKey>();
        foreach (var (name, keyCode) in new[] { (PracticeStep.Roster, (int)GlKeys.R), ("shift", (int)GlKeys.LShift), ("secondarymouse", 241) })
            bindings.Add(name, new HotKey { Code = name, CurrentMapping = new KeyCombination { KeyCode = keyCode } });
        var input = Mock<IInputAPI>((method, a) => method switch
        {
            "get_HotKeys" => bindings,
            "get_MouseX" => mx,
            "get_MouseY" => my,
            "get_KeyboardKeyStateRaw" => new bool[256],
            _ => null
        });
        var assets = Mock<IAssetManager>((method, a) =>
        {
            string path = Path.Combine(game, "assets/game", ((AssetLocation)a[0]!).Path);
            return Mock<IAsset>((m, _) => m == "get_Data" ? File.ReadAllBytes(path) : null);
        });
        var handbook = new ModSystemSurvivalHandbook();
        var cache = new Dictionary<string,object>();
        var tutorials = new ModSystemTutorial();
        ModSystem requestedSystem = handbook;
        var loader = Mock<IModLoader>((m, _) => m == "GetModSystem" ? requestedSystem : null);
        var opened = new List<string>();
        var protocols = new Dictionary<string, Action<LinkTextComponent>> { ["handbook"] = link => opened.Add(link.Href) };
        var events = Mock<IClientEventAPI>((m, a) =>
        {
            if (m == "EnqueueMainThreadTask") ((Action)a[0]!)();
            return m == "RegisterGameTickListener" ? 1L : null;
        });
        api = Mock<ICoreClientAPI>((method, a) => method switch
        {
            "get_Gui" => gui,
            "get_LinkProtocols" => protocols,
            "get_World" => world,
            "get_TesselatorManager" => manager,
            "get_Render" => render,
            "get_Logger" => logger,
            "get_Assets" => assets,
            "get_Input" => input,
            "get_Event" => events,
            "get_ModLoader" => loader,
            "get_ObjectCache" => cache,
            "get_IsShuttingDown" => false,
            "get_ElapsedMilliseconds" => 0L,
            _ => null
        });
        var menu = new PracticeStep(api, "community", "community");
        menu.MenuOpened();
        var keycap = menu.GetText(CairoFont.WhiteSmallText()).OfType<HotkeyComponent>().Single();
        check(keycap.DisplayText == bindings[PracticeStep.Roster].CurrentMapping.ToString() &&
            keycap.Font.Color[1] > keycap.Font.Color[0], "remapped civilization key is green");
        var drink = new PracticeStep(api, "drink", "drink");
        drink.DrinkMessage("start", "start", "");
        var caps = drink.GetText(CairoFont.WhiteSmallText()).OfType<HotkeyComponent>().ToArray();
        check(caps.Length == 2 && caps.All(cap => cap.Font.Color[1] > cap.Font.Color[0]), "green drink combination");
        foreach (var cap in caps.Append(keycap)) cap.Dispose();
        Console.WriteLine("PASS  Remapped civilization key and both drinking keycaps turn green");
        using (var test = new WorkshopScene(api))
        {
            int tested = 0;
            foreach (var s in scenes.Where(s => s.Motion is not ("grid" or "clay" or "knap" or "forge")))
            {
                test.Load(s);
                check(!test.Missing, "Missing mock model " + s.Text);
                Placement[] Frame(float t)
                {
                    AccessTools.Method(typeof(WorkshopScene),"Stage").Invoke(test,[t]);
                    var placements = ((List<Placement>)AccessTools.Field(typeof(WorkshopScene),"objects").GetValue(test)!).ToArray();
                    check(placements.Length >= 9 && placements.All(o => o.Size > 0 && float.IsFinite(o.Center.Length())),s.Text);
                    return placements;
                }
                var early = Frame(.29f);
                for (int i=0;i<=20;i++) Frame(i/20f);
                var end = Frame(1);
                check(early.SequenceEqual(Frame(.29f)), "seek " + s.Text);
                if (s.Layout == "filter-fill") check(end.Count(p=>p.Code=="game:charcoal")==2 &&
                    end.Any(p=>p.Code=="game:cloth-plain") && end.Any(p=>p.Code=="game:gravel-granite"),"filter layers");
                if (s.Layout == "fungi-1") check(end.Count(p=>p.Code==s.Part)==5,"mushroom logs");
                if (s.Layout == "lift-1") check(end.Count(p=>p.Code.StartsWith("elevatormod:shafttrack"))==10,"both lift tracks");
                if (s.Layout == "seed-1") check(Frame(.91f).Any(p=>p.Code=="game:crop-carrot-8") && end.Any(p=>p.Code=="game:seeds-carrot"),"seed crop");
                tested++;
            }
            Console.WriteLine($"PASS  {tested} non-grid scene layouts and reverse scrubbing");
            var reed = new CraftingRecipeIngredient { Quantity=2, ResolvedItemStack=new ItemStack(sample) };
            reed.ResolvedItemStack.Attributes.SetString("finish","natural");
            var product = new SampleItem { Code = new AssetLocation("game:basket-normal-reed") };
            recipes.Add(new GridRecipe { Width=3,Height=2,Enabled=true,ShowInCreatedBy=true,
                ResolvedIngredients=[reed,null,reed,reed,reed,reed],
                Output=new CraftingRecipeIngredient { ResolvedItemStack=new ItemStack(product) } });
            test.Load(scenes.Single(s=>s.Layout=="basket-1"));
            check(!test.Missing,"basket mock");
            var samples=(Dictionary<string,ItemStack>)AccessTools.Field(typeof(WorkshopScene),"samples").GetValue(test)!;
            check(samples["#slot0"].Attributes.GetString("finish")=="natural" && samples["#slot0"].StackSize==2 &&
                samples["#slot0"]!=samples["#slot1"] && reed.ResolvedItemStack.StackSize==1, "preserve recipe stack per position");
            float time = 0;
            for(int i=1;i<=10;i++)
            {
                time = test.Seek(time,1);
                check(test.GridAt(time).Clicks==i,"basket click "+i);
            }
            check(test.GridAt(test.Seek(time,1)).Finished && test.GridAt(test.Seek(time,-1)).Clicks==9,"basket reverse seek");
            Console.WriteLine("PASS  Ten basket placements, output and backward seek");
            var pageItem=new ItemStack(new SampleItem { Code = new AssetLocation("foodshelves:breadshelf-short-south") });
            pageItem.Attributes.SetString("type","selected");
            test.Load(scenes.Single(s=>s.Layout=="bread-0"),pageItem);
            check(samples["foodshelves:breadshelf*"].Collectible==pageItem.Collectible &&
                samples["foodshelves:breadshelf*"].Attributes.GetString("type")=="selected" &&
                !ReferenceEquals(samples["foodshelves:breadshelf*"],pageItem),"handbook variant and independent stack");
            test.Load(new SceneStep("wide","test:wide"));
            check(!test.Missing && meshUploads>0 && originalVertices.SequenceEqual(worldData.xyz),"world mesh upload");
            float radius=(float)AccessTools.Field(typeof(WorkshopScene),"sceneRadius").GetValue(test)!;
            check(radius>2,"do not normalize a six-block model to a single block");
            Console.WriteLine("PASS  Unmodified source geometry, multi-block bounds and independent, attributed stacks");
        }

        using var guide = new GuideClient(api, tutorials);
        requestedSystem = tutorials;
        using var hud = new HudTutorial(api);
        dialogs.Add(hud);
        AccessTools.Field(typeof(ModSystemTutorial), "capi").SetValue(tutorials, api);
        AccessTools.Field(typeof(ModSystemTutorial), "hud").SetValue(tutorials, hud);
        void Activate(string code)
        {
            AccessTools.Property(typeof(ModSystemTutorial), "CurrentTutorial").SetValue(tutorials, code);
            AccessTools.Field(typeof(ModSystemTutorial), "currentTutorialInst").SetValue(tutorials, tutorials.Tutorials[code]);
            hud.TryOpen();
            hud.loadHud(tutorials.Tutorials[code].PageCode);
        }
        void Click(string label)
        {
            var rich = hud.SingleComposer.GetRichtext("richtext");
            var link = rich.Components.OfType<LinkTextComponent>().Single(l => l.DisplayText == label);
            var box = link.BoundsPerLine[0];
            mx = (int)(rich.Bounds.renderX + box.X + box.Width / 2);
            my = (int)(rich.Bounds.renderY + box.Y + box.Height / 2);
            const int alt = 4;
            var down = new MouseEvent(mx, my, EnumMouseButton.Left, alt);
            var up = new MouseEvent(mx, my, EnumMouseButton.Left, alt);
            hud.OnMouseDown(down);
            hud.OnMouseUp(up);
            check(down.Handled && up.Handled, "HUD handled Alt-click on " + label);
        }
        var first = (PackFirstSteps)tutorials.Tutorials["firststeps"];
        Activate("firststeps");
        ProtectionNotice? Notice() => hud.SingleComposer.GetRichtext("richtext").Components.OfType<ProtectionNotice>().SingleOrDefault();
        check(Notice() == null, "no protection notice before server confirmation");
        entity.WatchedAttributes.SetInt(BeginnerProtection.SecondsKey, 1800);
        guide.UpdateProtection();
        check(Notice()?.Seconds == 1800, "server confirmation adds the countdown to the open HUD");
        var previousFont = GuiStyle.StandardFontName;
        string CheckNotice(string clock)
        {
            var rich = hud.SingleComposer.GetRichtext("richtext");
            var panel = rich.Bounds.ParentBounds;
            var notice = Notice()!;
            var last = notice.BoundsPerLine[^1];
            var gap = panel.InnerHeight - (last.Y + last.Height);
            var label = $"{Lang.CurrentLocale} at {RuntimeEnv.GUIScale} with {clock}";
            var lines = notice.Lines.Select(l => l.Text).ToArray();
            check(notice.Font.Color[0] > notice.Font.Color[1] && !notice.DisplayText.Contains('\n') &&
                lines[0].Contains(clock) && lines[0].Split(clock)[1].Any(char.IsLetter),
                "prose continues after the countdown " + label);
            check(string.Concat(lines) == notice.DisplayText && lines.All(l => !string.IsNullOrWhiteSpace(l)) &&
                notice.Lines.All(l => l.Bounds.X >= 0 && l.Bounds.X + notice.Font.GetTextExtents(l.Text).Width <= rich.Bounds.InnerWidth + 1),
                "complete protection text fits the HUD " + label);
            if (Lang.CurrentLocale == "en")
                check(lines.SkipLast(1).All(l => l.EndsWith(' ')) && notice.DisplayText.Contains("storage") &&
                    notice.DisplayText.Contains("attack"), "keep English words intact " + label);
            else check(lines.Length == 2 && notice.DisplayText.Contains("储物容器") && notice.DisplayText.Contains("攻击"),
                "compact Chinese notice " + label);
            check(gap is >= 0 and <= 2 && notice.BoundsPerLine.Zip(notice.BoundsPerLine.Skip(1),
                (a, b) => Math.Abs(b.Y - a.Y - a.Height) <= 1).All(ok => ok), "consistent line and bottom spacing " + label);
            if (RuntimeEnv.GUIScale == 1.125f && clock == "30:00")
            {
                var y = (int)notice.BoundsPerLine[0].Y - 5;
                using var surface = new Cairo.ImageSurface(Cairo.Format.Argb32, (int)panel.OuterWidth, (int)(panel.InnerHeight - y + panel.absPaddingY));
                using var context = new Cairo.Context(surface);
                context.SetSourceRGB(.23, .2, .16);
                context.Paint();
                context.Translate(panel.absPaddingX, -y);
                notice.ComposeElements(context, surface);
                surface.WriteToPng($"obj/protection-{Lang.CurrentLocale}.png");
            }
            return string.Join("\n", lines).Replace(clock, "{0}");
        }
        foreach (var locale in new[] { "zh-cn", "en" })
        {
            GuiStyle.StandardFontName = locale == "zh-cn" ? "Microsoft YaHei Light" : previousFont;
            Lang.ChangeLanguage(locale);
            foreach (var scale in new[] { .75f, 1, 1.125f, 1.5f, 2, 3 })
            {
                RuntimeEnv.GUIScale = scale;
                entity.WatchedAttributes.SetInt(BeginnerProtection.SecondsKey, 1800);
                Activate("firststeps");
                var initial = CheckNotice("30:00");
                entity.WatchedAttributes.SetInt(BeginnerProtection.SecondsKey, 671);
                guide.UpdateProtection();
                check(CheckNotice("11:11") == initial, "countdown refresh keeps line breaks stable");
            }
        }
        Console.WriteLine("PASS  Chinese and English protection text, live countdown wrapping and HUD bottom spacing at six scales");
        RuntimeEnv.GUIScale = 1;
        entity.WatchedAttributes.SetInt(BeginnerProtection.SecondsKey, 1800);
        Activate("firststeps");
        var notice = Notice()!;
        entity.WatchedAttributes.SetInt(BeginnerProtection.SecondsKey, 1799);
        guide.UpdateProtection();
        check(Notice() == notice && notice.DisplayText.Contains("29:59"), "countdown updates without rebuilding buttons");
        Click("Details");
        Click("Guide");
        check(opened.SequenceEqual(["handbook://seraph-controls", "handbook://seraph-quickstart"]), "HUD navigation");
        var previous = first.Current;
        Click("Skip");
        check(first.Current.index == 1, "Alt-click Skip advances first steps");
        check(Notice()!.DisplayText.Contains("29:59"), "changing steps keeps server countdown");
        entity.WatchedAttributes.RemoveAttribute(BeginnerProtection.SecondsKey);
        guide.UpdateProtection();
        check(Notice() == null && guide.Active && hud.IsOpened() && first.Current.index == 1,
            "expiry leaves tutorial open on the same step");
        guide.Advance(previous);
        check(first.Current.index == 1, "stale HUD click cannot skip another step");
        first.Skip(19); // Move from the cursor step to the confirmation in the 22-step core tutorial.
        hud.loadHud(((ITutorial)first).PageCode);
        Click("Got it");
        check(first.Current.text == "seraphguide:finish", "confirmation advances to the last step");
        var goals = new[] { new Goal("key", PracticeStep.Roster), new Goal("key", "shift") };
        var course = new Course("hud", "tools", "test", [], goals);
        var field = new FieldTutorial(api, guide, course, "HUD", goals.Select((g, i) =>
            (TutorialStepBase)new GoalStep(api, g, i, "seraphguidepackage")).ToArray());
        tutorials.Tutorials[course.Code] = field;
        Activate(course.Code);
        Click("Details");
        Click("All tutorials");
        check(opened.TakeLast(2).SequenceEqual(["handbook://seraph-tools", "handbook://tab-tutorial"]), "course navigation");
        Click("Skip");
        check(field.Current.index == 1, "Alt-click Skip advances a handbook course");
        Click("Skip");
        check(field.Complete && !hud.IsOpened(), "skipping the final step closes the HUD");
        Console.WriteLine("PASS  Native tutorial HUD Alt-click navigation, progression and stale clicks");
    }
}
