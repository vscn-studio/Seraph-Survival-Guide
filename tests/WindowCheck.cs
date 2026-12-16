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
        strings["tutorialstep-numbered"] = "{0}. {1}";
        strings["community"] = "Tap <hk>vsscs-tribe-roster</hk>";
        strings["drink"] = "Hold <hk>shift</hk> + <hk>secondarymouse</hk>";
        Lang.AvailableLanguages["en"] = Mock<ITranslationService>((method, a) =>
        {
            string key = (a.FirstOrDefault() as string ?? "").Replace("seraphguide:", "");
            return method switch
            {
                "HasTranslation" => true,
                "Get" or "GetIfExists" => string.Format(strings.GetValueOrDefault(key, key), a.LastOrDefault() as object[] ?? []),
                "get_LineBreakBehavior" => EnumLinebreakBehavior.AfterWord,
                _ => throw new NotSupportedException(method)
            };
        });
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
        var gui = Mock<IGuiAPI>((method, a) =>
        {
            switch (method)
            {
                case "get_OpenedGuis":
                case "get_LoadedGuis": return new List<GuiDialog>();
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
        var loader = Mock<IModLoader>((m, _) => m == "GetModSystem" ? handbook : null);
        var events = Mock<IClientEventAPI>((m, a) =>
        {
            if (m == "EnqueueMainThreadTask") ((Action)a[0]!)();
            return m == "RegisterGameTickListener" ? 1L : null;
        });
        api = Mock<ICoreClientAPI>((method, a) => method switch
        {
            "get_Gui" => gui,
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
        using var dialog = new VisualDialog(api);
        var stage = new SceneStep("Flint", "game:flint", "game:stick", "pair");
        var lesson = new Workshop("game", "tools", "Flint", [], [stage, stage]);
        dialog.Show([lesson,lesson]);
        dialog.OnRenderGUI(.016f);
        var c = dialog.SingleComposer;
        check(dialog.IsOpened() && visible > 0, "Viewport missing in GUI");
        check(guiRequests==0 && entityDraws>0 && worldDraws>0 && standardStops>0 && matrices["projectionMatrix"][11]==-1 &&
            matrices["modelMatrix"].All(float.IsFinite) && matrices["viewMatrix"].All(float.IsFinite),"world pass and perspective");
        Console.WriteLine("PASS  World shader pass, perspective camera, hand targets and no GUI item requests");
        foreach (var scale in new[] { 1f, 1.5f, 2f, 1f })
        {
            RuntimeEnv.GUIScale = scale;
            dialog.OnRenderGUI(.25f);
            c = dialog.SingleComposer;
            var dropdown = c.GetDropDown("lesson").Bounds;
            var reset = c.GetButton("reset").Bounds;
            var play = c.GetButton("play").Bounds;
            var prev = c.GetButton("prev").Bounds;
            var slider = c.GetSlider("position");
            var view = c.GetButton("view").Bounds;
            check(dropdown.renderX + dropdown.OuterWidth < view.renderX &&
                view.renderX + view.OuterWidth < reset.renderX &&
                prev.renderX + prev.OuterWidth < play.renderX && play.renderX + play.OuterWidth < c.GetButton("next").Bounds.renderX,
                "workshop controls overlap at " + scale);
            check(slider.GetValue() > 0 && slider.Bounds.OuterHeight == 20 * scale, "slider geometry and playback");
        }
        check(playerDraws > 0 && handDraws == playerDraws * 2, $"Player or held meshes missing {playerDraws}/{handDraws}");
        int count = playerDraws;
        void SwitchView()
        {
            var buttonBounds = dialog.SingleComposer.GetButton("view").Bounds;
            mx = (int)(buttonBounds.renderX + buttonBounds.InnerWidth/2);
            my = (int)(buttonBounds.renderY + buttonBounds.InnerHeight/2);
            dialog.OnMouseDown(new MouseEvent(mx, my, EnumMouseButton.Left, 0));
            dialog.OnMouseUp(new MouseEvent(mx, my, EnumMouseButton.Left, 0));
            dialog.OnRenderGUI(.01f);
            c = dialog.SingleComposer;
        }
        SwitchView();
        check(count + 1 == playerDraws, "close-up preserves hand attachments");
        SwitchView();
        check(count + 2 == playerDraws, "return to player view");
        check(OpenTK.Graphics.OpenGL.GL.GetError() == OpenTK.Graphics.OpenGL.ErrorCode.NoError, "animation UBO upload");
        Console.WriteLine("PASS  Third person mesh, hand attachments, animation buffer and view toggle");
        var track = c.GetSlider("position").Bounds;
        mx = (int)(track.renderX + track.InnerWidth * .62);
        my = (int)(track.renderY + track.InnerHeight / 2);
        dialog.OnMouseDown(new MouseEvent(mx, my, EnumMouseButton.Left, 0));
        dialog.OnMouseUp(new MouseEvent(mx, my, EnumMouseButton.Left, 0));
        dialog.OnRenderGUI(.1f);
        c = dialog.SingleComposer;
        int paused = c.GetSlider("position").GetValue();
        dialog.OnRenderGUI(.6f);
        check(paused is >= 58 and <= 66 && c.GetSlider("position").GetValue() == paused, "scrub should pause playback");
        var next = c.GetButton("next").Bounds;
        mx = (int)(next.renderX + next.InnerWidth / 2);
        my = (int)(next.renderY + next.InnerHeight / 2);
        dialog.OnMouseDown(new MouseEvent(mx, my, EnumMouseButton.Left, 0));
        dialog.OnMouseUp(new MouseEvent(mx, my, EnumMouseButton.Left, 0));
        dialog.OnRenderGUI(.016f);
        check(!dialog.SingleComposer.GetButton("next").Enabled, "Next did not advance");
        dialog.TryClose();
        Console.WriteLine("PASS  Native 3D dialog, visible mesh and Next button");

        using var client = new GuideClient(api, new ModSystemTutorial());
        AccessTools.Field(typeof(ModSystemSurvivalHandbook), "capi").SetValue(handbook, api);
        AccessTools.Field(typeof(VisualLibrary), "lessons").SetValue(client.Visuals, new[] { lesson });
        var page = new GuiHandbookTextPage { Title = "Tools", Text = "Test", pageCode = "seraph-tools" };
        page.Init(api);
        var body = ElementBounds.Fixed(9, 45, 500, 470);
        var clip = body.ForkBoundingParent();
        var panel = ElementBounds.Fixed(0, 0, 550, 560).WithFixedPadding(15);
        using var composer = gui.CreateCompo("handbook-detail", panel.ForkBoundingParent())
            .AddShadedDialogBG(panel).BeginChildElements(panel).BeginClip(clip);
        AccessTools.Method(typeof(ModSystemSurvivalHandbook), "onComposePage")
            .Invoke(handbook, [page, composer, body, null]);
        check(composer.LastAddedElement == composer.GetRichtext("richtext"), "Lost handbook scroll target");
        composer.EndClip().AddToggleButton("Pause game", CairoFont.WhiteDetailText(), _ => { },
            ElementBounds.Fixed(370, -5, 100, 22), "pausegame").EndChildElements().Compose();
        var button = composer.GetToggleButton("seraphguide-visual").Bounds;
        var pause = composer.GetToggleButton("pausegame").Bounds;
        check(button.renderY == pause.renderY && button.OuterWidth == pause.OuterWidth &&
            button.OuterHeight == pause.OuterHeight && button.renderX + button.OuterWidth + 10 == pause.renderX,
            "Visual button should match and precede Pause game");
        check(button.renderY + button.OuterHeight < body.renderY, "Header overlaps page content");
        mx = (int)(button.renderX + button.OuterWidth / 2);
        my = (int)(button.renderY + button.OuterHeight / 2);
        composer.OnMouseDown(new MouseEvent(mx, my, EnumMouseButton.Left, 0));
        composer.OnMouseUp(new MouseEvent(mx, my, EnumMouseButton.Left, 0));
        var opened = (VisualDialog?)AccessTools.Field(typeof(VisualLibrary), "dialog").GetValue(client.Visuals);
        check(opened?.IsOpened() == true, "Handbook click failed");
        Console.WriteLine("PASS  Patched vanilla handbook header, scroll bounds and visual tutorial click");
    }
}

