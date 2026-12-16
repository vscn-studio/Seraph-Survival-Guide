using System.Numerics;
using System.Runtime.InteropServices;
using OpenTK.Graphics.OpenGL;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;

namespace SeraphSurvivalGuide;

// Positions are in scene units, with +Y up and +Z towards the viewer.
internal readonly record struct Placement(string Code, Vector3 Center, float Size, float Spin = 0, float Tilt = 0, int Quantity = 1, Vector3? Stretch = null, float Roll = 0, float Bank = 0);

internal sealed partial class WorkshopScene(ICoreClientAPI api) : IDisposable
{
    private sealed record Model(MultiTextureMeshRef Mesh, Matrix4x4 Basis, bool Color, bool Shaded, CollectibleObject Item = null, float Height = 1, int Heat = 0, Vector3? Min = null, Vector3? Max = null);
    private readonly Dictionary<string, Model> models = [];
    private readonly List<Placement> objects = [];
    private readonly List<MultiTextureMeshRef> uploaded = [];
    private void FreeModels()
    {
        foreach (var mesh in uploaded) mesh.Dispose();
        uploaded.Clear();
        models.Clear();
    }
    private readonly List<Placement> grid = [];
    private readonly WorkshopViewport viewport = new(api.Render);
    private SceneStep step;
    private FormingPreview forming;
    private readonly List<string> tools = [];
    private readonly Dictionary<string, string> ingredientNames = [];
    private bool Surface => Grid || step.Layout is "basket-0" or "starter-0" or "torch-0";
    internal bool Forming => forming != null;
    internal bool Rkn => api.ModLoader.GetMod("rkncrafting") != null;
    internal bool MultipleTools => tools.Count > 1;
    internal bool Failed { get; private set; }
    internal bool Missing { get; private set; }
    internal bool Grid => step.Motion == "grid";
    internal string Materials { get; private set; }

    internal static bool CanShowGrid(GridRecipe recipe) =>
        recipe.Enabled && recipe.ShowInCreatedBy && recipe.Width is > 0 and <= 3 && recipe.Height is > 0 and <= 3
        && recipe.Output?.ResolvedItemStack?.Collectible?.Code != null
        && recipe.ResolvedIngredients?.Any(i => i != null) == true
        && recipe.ResolvedIngredients.All(i => i == null || i.ResolvedItemStack?.Collectible?.Code != null);

    private ItemStack example;
    internal void Load(SceneStep value, ItemStack pageStack = null)
    {
        example=pageStack;
        step = value;
        Failed = Missing = false;
        Materials = null;
        sceneRadius = 1;
        sceneCenter = Vector3.Zero;
        grid.Clear();
        samples.Clear();
        passes.Clear();
        recipeTime = 1;
        tools.Clear();
        ingredientNames.Clear();
        forming?.Dispose();
        forming = null;
        FreeModels();
        try
        {
            GridRecipe match = null;
            if (step.Motion == "join" && step.Result != null)
            {
                match = FindOutput(step.Result);
                if (match == null) step = step with { Layout = "reference" };
                else
                    step = step with { Base = Soil, Part = null, Motion = "grid", Result = match.Output.ResolvedItemStack.Collectible.Code.ToString() };
            }
            PrepareStage();
            if (step.Motion == "forge") Resolve(Soil);
            // Optional scenery should never hide an available workpiece.
            actorFailed = false;
            Missing = false;
            Resolve(step.Base);
            Resolve(step.Part);
            if (!Grid) Resolve(step.Result);
            PrepareStates();
            if (step.Motion is "pair" or "assemble")
            {
                try { PrepareBundle(); }
                catch (Exception ex) { api.Logger.Warning("[seraphguide] Composite preview: {0}",ex.Message); }
            }
            if (step.Motion is "knap" or "clay" or "forge")
            {
                forming = FormingPreview.Load(api, step);
                Missing |= forming == null;
                return;
            }
            if (step.Motion == "fuel")
                for (int i = 2; i <= 4; i++) Resolve("game:firepit-construct" + i);
            if (step.Motion == "split") Resolve("game:log-placed-oak-ud");
            if (!Grid) { MeasureStage(); return; }
            var recipe = match ?? FindOutput(step.Result);
            if (recipe == null) { Missing = true; return; }
            step = step with { Result = Sample("#result", recipe.Output.ResolvedItemStack,recipe.Output.Quantity) };
            recipeTime = Math.Clamp(recipe.Attributes?["craftingTimeModifier"].AsFloat(1) ?? 1, .25f, 10);
            var held = new List<CraftingRecipeIngredient>();
            var tags = Rkn ? api.CollectibleTagRegistry.CreateTagSet(["tool"]) : default;
            bool HandTool(CraftingRecipeIngredient ingredient) => Rkn && ingredient.ResolvedItemStack.Item is { } item
                && tags.IsFullyContainedIn(item.Tags);
            var slots = GridSlots(recipe, HandTool, held);
            if (slots.Count == 0) { Missing = true; return; }
            Materials = string.Join(" · ", slots.GroupBy(slot => slot.Ingredient.ResolvedItemStack.GetName())
                .Select(g => $"{g.Key} × {g.Sum(slot => slot.Ingredient.Quantity)}"));
            Materials += " → " + recipe.Output.ResolvedItemStack.GetName() + " × " + Math.Max(1, recipe.Output.Quantity);
            if (held.Count > 0)
                Materials += "　" + Lang.Get("seraphguide:held-tools") + "　" +
                    string.Join(" → ", held.Select(i => i.ResolvedItemStack.GetName()));
            foreach (var ingredient in held)
            {
                string code = Sample("#tool"+tools.Count,ingredient.ResolvedItemStack,1);
                ingredientNames[code] = ingredient.ResolvedItemStack.GetName();
                tools.Add(code);
            }
            PreparePasses(recipe);
            foreach (var (ingredient, x, z) in slots)
            {
                string code = Sample("#slot"+grid.Count,ingredient.ResolvedItemStack,ingredient.Quantity);
                ingredientNames[code] = ingredient.ResolvedItemStack.GetName();
                grid.Add(new(code, new(x * .33f, .025f, z * .33f), .26f, Tilt: -1.57f,
                    Quantity: Math.Max(1, ingredient.Quantity)));
            }
            PrepareSurface();
        }
        catch (Exception e) { Missing = true; api.Logger.Warning("[seraphguide] Scene {0}: {1}", step.Text, e.Message); }
    }

    // RKN removes hand tools and trims empty outer rows/columns, preserving interior gaps.
    internal static List<(CraftingRecipeIngredient Ingredient, int X, int Z)> GridSlots(GridRecipe recipe,
        System.Func<CraftingRecipeIngredient, bool> handTool, List<CraftingRecipeIngredient> held)
    {
        var cells = new List<(CraftingRecipeIngredient Ingredient, int X, int Z)>();
        for (int i = 0; i < recipe.ResolvedIngredients.Length; i++)
        {
            var ingredient = recipe.ResolvedIngredients[i];
            if (ingredient == null) continue;
            if (recipe.ResolvedIngredients.Length > 1 && handTool(ingredient)) held.Add(ingredient);
            else cells.Add((ingredient, i % recipe.Width, i / recipe.Width));
        }
        if (cells.Count == 0) return cells;
        int left = cells.Min(c => c.X), far = cells.Min(c => c.Z);
        int x0 = left + (cells.Max(c => c.X) - left + 1) / 2;
        int z0 = far + (cells.Max(c => c.Z) - far + 1) / 2;
        return cells.Select(c => (c.Ingredient, c.X - x0, c.Z - z0)).ToList();
    }

    private void Resolve(string code)
    {
        if (code == null || models.ContainsKey(code)) return;
        try { ResolveModel(code); }
        catch (Exception e)
        {
            Missing = true;
            api.Logger.Warning("[seraphguide] Model {0}: {1}", code, e.Message);
        }
    }

    internal bool Draw(ElementBounds area, float phase, float yaw, float pitch, float zoom, bool close = false)
    {
        try
        {
            bool focused = !Missing && close && (Forming || Grid);
            if (!actorFailed && !Missing)
            {
                try { actor = WorkshopActor.Get(api.World.Player?.Entity, ActionCode, actor); }
                catch (Exception ex) { DisableActor(ex); }
            }
            bool staged = !focused && !Missing;
            if (!Missing)
            {
                Stage(phase);
                if (actor == null && staged)
                {
                    if (right != null) objects.Add(new(right,new(-.28f,.08f,.13f),.48f));
                    if (left != null) objects.Add(new(left,new(.31f,.08f,.13f),.48f));
                }
                if (focused && Forming && Stroke(phase).Index == forming.Count-1 && right==step.Result)
                {
                    float y=Floor+(step.Motion=="forge"?Unit*.625f:0);
                    objects.Add(new(right,new(.36f,y+.08f,.1f),.3f));
                }
            }
            else
            {
                objects.Clear();
                objects.Add(new(step.Base,Vector3.Zero,1));
            }
            if (!Missing) DrawGuides(phase);
            viewport.Draw(area, shader =>
            {
                var view = Matrix4x4.CreateRotationY(yaw) * Matrix4x4.CreateRotationX(pitch);
                float ratio = (float)(area.InnerHeight / area.InnerWidth);
                float fit = staged ? zoom * Math.Min(.775f, .63f / ratio) : zoom;
                if (focused)
                {
                    // Center the same world geometry on the interaction plane.
                    float y=Floor+(step.Motion=="forge"?Unit*.625f:0);
                    float azimuth=Grid?MathF.PI/2:0;
                    view = Matrix4x4.CreateTranslation(-.36f,-y,-.1f)*Matrix4x4.CreateRotationY(azimuth)*view;
                    fit *= Grid ? 1.68f/Unit : 1/(Unit*forming.Scale);
                }
                if (staged && close)
                {
                    bool hands = InHands;
                    var focus = hands ? new Vector3(0, .05f, .12f) : sceneRadius>1 ? sceneCenter : new Vector3(.36f, -.24f, .1f);
                    view = Matrix4x4.CreateTranslation(-focus) * view;
                    fit = zoom * (hands ? 1.8f : 1.23f/sceneRadius);
                }
                else if (staged)
                {
                    view = Matrix4x4.CreateTranslation(-sceneCenter) * view * Matrix4x4.CreateTranslation(0,.11f,0);
                    fit /= sceneRadius;
                }
                // Perspective for the world. Keep the top-down work surface
                // parallel so rows stay aligned while counting cells.
                Matrix4x4 projection;
                if (staged)
                {
                    const float focal = 2.85f;
                    view *= Matrix4x4.CreateTranslation(0,0,-focal/fit);
                    projection = Matrix4x4.CreatePerspectiveFieldOfView(2*MathF.Atan(1/focal),1/ratio,.025f,128);
                    projection.M22 *= -1;
                }
                else projection = Matrix4x4.CreateScale(fit * ratio, -fit, -.08f);
                bool worldDrawn = RenderWorld(shader,view,projection);
                foreach (var obj in objects)
                {
                    bool guide = obj.Code is "#guide" or "#focus";
                    if (obj.Code == null || (worldDrawn && !guide) || !models.TryGetValue(guide ? Soil : obj.Code, out var model)) continue;
                    var world = Transform(obj,model) * view;
                    if (guide)
                    {
                        shader.Uniform("noTexture", 1f);
                        shader.Uniform("rgbaIn", 1f, obj.Code == "#focus" ? .72f : .94f, obj.Code == "#focus" ? .1f : .77f, 1f);
                    }
                    DrawMesh(shader, model.Mesh, world, projection, !guide && model.Color, !guide && model.Shaded);
                    if (guide)
                    {
                        shader.Uniform("noTexture", 0f);
                        shader.Uniform("rgbaIn", 1f, 1f, 1f, 1f);
                    }
                }
                if (forming?.Outline is { } outline && objects.FirstOrDefault(o=>o.Code=="#work") is { Code: "#work" } work)
                {
                    shader.Uniform("noTexture",1f);
                    DrawMesh(shader,outline,Transform(work,models["#work"]) * view,projection,true,false);
                    shader.Uniform("noTexture",0f);
                }
                if (staged && actor != null)
                {
                    try { DrawPlayer(shader, view, projection); }
                    catch (Exception ex) { DisableActor(ex); }
                }
            });
            return true;
        }
        catch (Exception e)
        {
            Failed = Missing = true;
            api.Logger.Warning("[seraphguide] Could not render {0}: {1}", step.Text, e);
            return false;
        }
    }

    private static Matrix4x4 Transform(Placement obj,Model model) =>
        model.Basis * Matrix4x4.CreateScale((obj.Stretch ?? Vector3.One) * obj.Size)
                        * Matrix4x4.CreateRotationY(obj.Roll) * Matrix4x4.CreateRotationZ(obj.Bank) * Matrix4x4.CreateRotationX(obj.Tilt) * Matrix4x4.CreateRotationY(obj.Spin)
                        * Matrix4x4.CreateTranslation(obj.Center);

    private bool worldShaderFailed;
    private bool RenderWorld(IShaderProgram gui, Matrix4x4 view, Matrix4x4 projection)
    {
        if (worldShaderFailed || api.World.Player?.Entity?.Pos == null) return false;
        var pos = LightPosition;
        IStandardShaderProgram standard = null;
        try
        {
            gui.Stop();
            standard = api.Render.PreparedStandardShader(pos.X,pos.Y,pos.Z);
            if (standard == null) return false;
            viewport.Upload(standard,"viewMatrix",view);
            viewport.Upload(standard,"projectionMatrix",projection);
            standard.DontWarpVertices = 1;
            standard.OverlayOpacity = 0;
            standard.AlphaTest = .05f;
            standard.TempGlowMode = 0;
            standard.FogDensityIn = 0;
            standard.FogMinIn = 0;
            int lastHeat = -1;
            foreach (var obj in objects)
            {
                if (obj.Code == null || !models.TryGetValue(obj.Code,out var model)) continue;
                if (model.Heat != lastHeat)
                {
                    var color = Vintagestory.API.MathTools.ColorUtil.GetIncandescenceColorAsColor4f(model.Heat);
                    int glow = Math.Clamp((model.Heat-550)/2,0,255);
                    standard.ExtraGlow = glow;
                    standard.RgbaGlowIn = new(color[0],color[1],color[2],glow/255f);
                    lastHeat=model.Heat;
                }
                standard.NormalShaded=model.Shaded?1:0;
                viewport.Upload(standard,"modelMatrix",Transform(obj,model));
                api.Render.RenderMultiTextureMesh(model.Mesh,"tex");
            }
            return true;
        }
        catch (Exception e)
        {
            GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
            worldShaderFailed=true;
            api.Logger.Warning("[seraphguide] World shader fallback: {0}",e.Message);
            return false;
        }
        finally
        {
            try { standard?.Stop(); }
            finally { gui.Use(); }
        }
    }

    private void DisableActor(Exception ex)
    {
        actorFailed = true;
        actor = null;
        api.Logger.Warning("[seraphguide] Using workpiece view for {0}: {1}", step.Text, ex);
    }

    private void DrawGuides(float phase)
    {
        // Draw on the actual interaction plane. Guide boxes use an untextured
        // cube and do not need an atlas allocation or a new buffer per click.
        void Outline(Vector3 center, float size, float width, string code)
        {
            foreach (int d in new[] { -1, 1 })
            {
                objects.Add(new(code,center + new Vector3(d*size/2,0,0),1,Stretch:new(width,width,size+width)));
                objects.Add(new(code,center + new Vector3(0,0,d*size/2),1,Stretch:new(size,width,width)));
            }
        }
        if (Forming)
        {
            int i = Stroke(phase).Index;
            if (i >= forming.Count - 1) return;
            float scale = Unit * forming.Scale;
            float y = Floor + (step.Motion == "forge" ? Unit*.625f : 0);
            var origin = new Vector3(.36f,y+forming.BaseOffset*scale,.1f);
            float width = forming.Pitch * scale;
            Outline(origin + forming.Focus(i+1)*scale + new Vector3(0,width*.52f,0),width,width*.1f,"#focus");
            return;
        }
        if (!Surface || !Grid && phase < .47f) return;
        var moment = GridAt(phase);
        if (Grid && moment.Finished) return;
        const float unit = Unit;
        Vector3 center = new(.36f,Floor+.006f,.1f);
        for (int i = -1; i <= 1; i++)
        for (int j = -1; j <= 1; j++)
            Outline(center + new Vector3(i,0,j)*(.33f*unit),.33f*unit,.004f*unit,"#guide");
        if (!Grid || moment.Pass >= 0) return;
        int n = moment.Clicks;
        foreach (var cell in grid)
        {
            if (n < cell.Quantity)
            {
                var p = new Vector3(-cell.Center.Z,cell.Center.Y,cell.Center.X);
                Outline(center + p*unit,.31f*unit,.012f*unit,"#focus");
                return;
            }
            n -= cell.Quantity;
        }
    }

    public void Dispose()
    {
        actor = null;
        example=null;
        samples.Clear();
        held.Clear();
        FreeModels();
        forming?.Dispose();
        forming = null;
        viewport.Dispose();
    }
}

// A separate depth attachment keeps scene geometry out of the handbook's
// depth buffer. Composite it as a single texture at the inset's GUI depth.
internal sealed class WorkshopViewport(IRenderAPI render) : IDisposable
{
    private FrameBufferRef target;
    private readonly int[] rect = new int[4];
    private readonly float[] clear = new float[4], matrix = new float[16];

    internal void Upload(IShaderProgram shader, string name, Matrix4x4 value)
    {
        MemoryMarshal.Write(MemoryMarshal.AsBytes(matrix.AsSpan()), in value);
        shader.UniformMatrix(name, matrix);
    }

    private void Resize(int w, int h)
    {
        if (target?.Width == w && target.Height == h) return;
        Dispose();
        target = render.CreateFrameBuffer(new FramebufferAttrs("seraphguide", w, h)
        {
            Attachments = [
                new() { AttachmentType = EnumFramebufferAttachment.ColorAttachment0,
                    Texture = new RawTexture { Width = w, Height = h } },
                new() { AttachmentType = EnumFramebufferAttachment.DepthAttachment,
                    Texture = new RawTexture { Width = w, Height = h,
                        PixelInternalFormat = EnumTextureInternalFormat.DepthComponent32,
                        PixelFormat = EnumTexturePixelFormat.DepthComponent } }
            ]
        });
    }

    internal void Draw(ElementBounds area, Action<IShaderProgram> draw)
    {
        var previous = render.CurrentFrameBuffer;
        var shader = render.CurrentActiveShader;
        GL.GetInteger(GetPName.Viewport, rect);
        GL.GetFloat(GetPName.ColorClearValue, clear);
        var func = (DepthFunction)GL.GetInteger(GetPName.DepthFunc);
        bool depth = GL.IsEnabled(EnableCap.DepthTest), cull = GL.IsEnabled(EnableCap.CullFace);
        bool write = GL.GetBoolean(GetPName.DepthWritemask), clip = GL.IsEnabled(EnableCap.ScissorTest);
        try
        {
            double ratio = Math.Min(1, 1920 / area.InnerWidth);
            Resize((int)(area.InnerWidth * ratio), (int)(area.InnerHeight * ratio));
            render.CurrentFrameBuffer = target;
            render.GlViewport(0, 0, target.Width, target.Height);
            render.GlScissorFlag(false);
            render.GlDisableCullFace();
            render.GLEnableDepthTest();
            render.GLDepthMask(true);
            GL.DepthFunc(DepthFunction.Less);
            GL.ClearColor(0, 0, 0, 0);
            GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
            shader.Uniform("rgbaIn", 1f, 1f, 1f, 1f);
            shader.Uniform("applyAnimation", 0);
            shader.Uniform("extraGlow", 0);
            shader.Uniform("darkEdges", 0);
            shader.Uniform("transparentCenter", 0);
            shader.Uniform("overlayOpacity", 0f);
            shader.Uniform("noTexture", 0f);
            shader.Uniform("applyModelMat", 1);
            shader.Uniform("alphaTest", .08f);
            Upload(shader, "projectionMatrix", Matrix4x4.Identity);
            draw(shader);
        }
        finally
        {
            render.CurrentFrameBuffer = previous;
            render.GlViewport(rect[0], rect[1], rect[2], rect[3]);
            GL.ClearColor(clear[0], clear[1], clear[2], clear[3]);
            GL.DepthFunc(func);
            render.GLDepthMask(write);
            if (!depth) render.GLDisableDepthTest();
            if (cull) render.GlEnableCullFace();
            render.GlScissorFlag(clip);
            shader.Uniform("applyAnimation", 0);
            shader.Uniform("noTexture", 0f);
            shader.Uniform("rgbaIn", 1f, 1f, 1f, 1f);
            shader.Uniform("applyModelMat", 0);
            shader.Uniform("normalShaded", 0);
            shader.Uniform("applyColor", 0);
            shader.Uniform("alphaTest", 0f);
            shader.UniformMatrix("modelViewMatrix", render.CurrentModelviewMatrix);
            shader.UniformMatrix("projectionMatrix", render.CurrentProjectionMatrix);
        }
        render.Render2DTexture(target.ColorTextureIds[0], (float)area.renderX, (float)area.renderY, (float)area.InnerWidth, (float)area.InnerHeight, 60);
    }

    public void Dispose()
    {
        if (target == null) return;
        render.DestroyFrameBuffer(target);
        render.GLDeleteTexture(target.ColorTextureIds[0]);
        render.GLDeleteTexture(target.DepthTextureId);
        target = null;
    }
}



