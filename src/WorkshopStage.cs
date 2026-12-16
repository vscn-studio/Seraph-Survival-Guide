using System.Numerics;
using Vintagestory.API.Client;
using Vintagestory.API.Common;

namespace SeraphSurvivalGuide;

internal sealed partial class WorkshopScene
{
    private const float Floor = -.77f;
    private const string Oak = "game:planks-oak-ns", Soil = "game:soil-medium-none";
    private const string Anvil = "game:anvil-copper", Basin = "vsslssmod:drainpot", Filter = "vsslssmod:filterpot";
    private const string Bucket = "game:woodbucket", Log = "game:log-placed-oak-ud";
    private const string Grass = "game:tallgrass-short-free", Granite = "game:stone-granite";
    private const string Chimney = "vsslssmod:chimney", Screw = "archimedes_screw:water-archimedesscrew-ported-north";
    private const string Boiler = "game:verticalboiler-north";
    private readonly Dictionary<(string, bool), ItemRenderInfo> held = [];
    private WorkshopActor actor;
    private bool actorFailed;
    private string right, left;
    private Matrix4x4 playerWorld;
    private bool Outdoors => step.Motion is "fuel" or "split" or "clay" or "knap" or "grid" ||
        step.Base.StartsWith("loggingmod:") || step.Base.StartsWith("game:firepit") || step.Base == Soil ||
        step.Base.StartsWith("game:farmland") || step.Layout is "seed-1" or "fish-0" or "fish-1" or "ship-1" or "fallow-0" or "fallow-1";
    private bool InHands => step.Layout != "reference" && (step.Motion is "pair" or "assemble" or "join" ||
        step.Layout is "spindle-1" or "map-0" or "compass-0");
    private string ActionCode => step.Layout == "reference" ? "show" : step.Motion == "work" && step.Part?.StartsWith("game:axe-") == true ? "chop" : step.Motion;

    private void PrepareStage()
    {
        actor = null;
        actorFailed = false;
        held.Clear();
        Resolve(Outdoors ? Soil : Oak);
        if (Outdoors) { Resolve(Grass); Resolve(Granite); }
        if (step.Base == Chimney) Resolve("game:firepit-cold");
        if (step.Base == "archimedes_screw:water-archimedesscrew-straight") Resolve(Screw);
        if (step.Base == "game:condenser*") Resolve(Boiler);
        if (step.Motion == "forge") Resolve(Anvil);

        if (step.Base is Filter or Basin || step.Part == Basin)
        {
            Resolve(Basin);
            Resolve(Bucket);
        }
        foreach (string code in step.Props ?? []) Resolve(code);
        
    }

    private float Height(string code, float size) =>
        models.TryGetValue(code, out var m) ? size * m.Height : size;

    private void Stage(float phase)
    {
        objects.Clear();
        right = left = null;
        bool done = phase >= .81f;
        float progress = Math.Clamp((phase - .06f) / .68f, 0, 1);
        float smooth = progress * progress * (3 - 2 * progress);
        string b = step.Base, part = step.Part, output = step.Result;
        float x = .36f, z = .1f;
        float repeats = step.Motion switch
        {
            "fuel" => 4, "grid" => Math.Max(1, grid.Count), "feed" when b == Anvil => 2,
            "forge" or "knap" or "clay" => 9, "split" => 3, "work" => 5,
            "pair" or "assemble" or "join" => 4, _ => 1
        };
        float tick = progress * repeats;
        float cycle = tick >= repeats ? 0 : tick % 1;
        float scale = .76f;
        float playerX = -.53f;
        float facing = MathF.PI - .27f;
        if (InHands)
        {
            playerX = -.12f;
            facing = MathF.PI - 1.25f;
        }
        if (Grid || Forming) playerX = -.31f;
        if (!InHands && step.Motion is ("split" or "work")) playerX = -.39f;
        if (Forming)
        {
            var (i, beat) = Stroke(phase);
            // Native hammerhit contacts the anvil just past the halfway point.
            // Land on the operation boundary, then play the recovery frames.
            cycle = i == forming.Count-1 ? 0 : (beat + (step.Motion == "forge" ? .59f : .5f)) % 1;
            var aim = Vector3.Lerp(forming.Focus(Math.Max(1,i)),forming.Focus(i+1),Math.Clamp(beat*2,0,1)) * (.76f * forming.Scale);
            facing = MathF.PI - MathF.Atan2(z+.18f+aim.Z, x-playerX+aim.X);
        }
        if (Grid)
        {
            var moment = GridAt(phase);
            cycle = moment.Finished || moment.Reload ? 0 : (Math.Max(0, (phase * Duration - .65f) / .55f) + .5f) % 1;
            int n = moment.Clicks;
            foreach (var cell in grid)
            {
                if (n < cell.Quantity)
                {
                    facing = MathF.PI - MathF.Atan2(z+.18f+cell.Center.X*.76f,x-playerX-cell.Center.Z*.76f);
                    break;
                }
                n -= cell.Quantity;
            }
        }
        if (step.Layout == "candles-2") cycle = phase < .924f ? phase*6.5f % 1 : 0;
        if (step.Layout == "filter-coal") cycle = phase < .77f ? (phase*2.6f+.5f)%1 : 0;
        if (step.Layout == "compass-0") cycle = phase*Duration < 10.5f ? .5f : 0;
        if (step.Motion == "fuel") cycle = tick < 4 ? (tick+.5f)%1 : 0;
        playerWorld = Matrix4x4.CreateTranslation(-.5f, 0, -.5f) * Matrix4x4.CreateScale(scale)
            * Matrix4x4.CreateRotationY(facing) * Matrix4x4.CreateTranslation(playerX, Floor, -.18f);
        if (step.Layout == "vat-1")
            playerWorld *= Matrix4x4.CreateTranslation(x-playerX+.1f*MathF.Sin(progress*MathF.Tau),.16f,.28f);
        if (step.Layout == "roll-1")
            playerWorld *= Matrix4x4.CreateTranslation(.65f*Math.Clamp((phase-.08f)/.65f,0,1),0,0);
        actor?.Pose(cycle);

        // A small, cut-away patch of terrain keeps standing and placement heights legible.
        string ground = Outdoors ? Soil : Oak;
        bool plants = step.Layout is "seed-0" or "seed-1";
        bool shore = step.Layout is "fish-0" or "fish-1";
        bool fallow = step.Layout is "fallow-0" or "fallow-1";
        float offsetX = plants || shore || step.Layout is "press-0" or "press-1" ? 0 : x;
        float offsetZ = z;
        if (plants || shore) x=offsetX;
        int rangeX = step.Layout is "press-1" or "press-0" ? 5 : 1;
        for (int i = -rangeX; i <= rangeX; i++)
        for (int j = -1; j <= 1; j++)
        {
            if ((plants || fallow) && j==0 && (i==0 || i==1 && step.Layout=="seed-1")) continue;
            float depth = shore && i>=0 ? Unit : 0;
            objects.Add(new(ground,new(i*Unit+offsetX,Floor-Unit/2-depth,j*Unit+offsetZ),Unit));
        }

        float Place(string code, float bottom, float size, float dx = 0, float dz = 0, float spin = 0)
        {
            if (code == null) return bottom;
            float height = Height(code, size);
            objects.Add(new(code, new(x + dx, bottom + height / 2, z + dz), size, spin));
            return bottom + height;
        }
        void Transfer(string code, Vector3 destination, float amount, float size)
        {
            if (code == null) return;
            // Interactions place a block/stack on click. Do not fly it through the air.
            if (amount < .58f) right = code;
            else objects.Add(new(code, destination, size));
        }

        if (Outdoors && !plants && !shore)
        {
            Place(Grass, Floor, .39f, -1.02f, -.85f);
            Place(Grass, Floor, .28f, .54f, -.78f);
            Place(Granite, Floor, .22f, -.95f, .56f, .76f);
            Place(Granite, Floor, .14f, -1.08f, .61f);
        }
        if (Forming)
        {
            bool forge = step.Motion == "forge";
            float y = Floor;
            if (forge) { Place(Anvil, Floor, Unit); y += Unit*.625f; }
            int index = Stroke(phase).Index;
            if (index == forming.Count - 1)
            {
                if (step.Motion == "clay") Place(output, y, Unit);
                else right = output;
            }
            else
            {
                right = part;
                forming.Update(api, index);
                models["#work"] = new(forming.Mesh, Matrix4x4.Identity, true, true, Heat: forge ? CopperHeat : 0);
                float unit = .76f * forming.Scale;
                objects.Add(new("#work", new(x, y + forming.BaseOffset * unit, z), unit));
            }
            return;
        }
        if (Grid)
        {
            var moment = GridAt(phase);
            if (moment.Finished) { Place(output, Floor, .2f*Unit); return; }
            if (moment.Reload || moment.Pass > 0)
            {
                Place(passes[moment.Reload ? moment.Pass : moment.Pass - 1], Floor, .23f);
            }
            else
            {
                int placed = moment.Clicks;
                foreach (var cell in grid)
                {
                    if (placed > 0)
                    {
                        var offset = new Vector3(-cell.Center.Z, cell.Center.Y, cell.Center.X);
                        objects.Add(cell with { Center = new Vector3(x, Floor, z) + offset * .76f, Size = cell.Size * .76f, Spin = -MathF.PI/2 });
                    }
                    if (placed < cell.Quantity) { right = cell.Code; break; }
                    placed -= cell.Quantity;
                }
            }
            if (!moment.Reload && moment.Pass >= 0 && tools.Count > 0) right = tools[moment.Pass];
            return;
        }
        if (SpecificStage(phase, progress, x, z)) return;
        if (b == Anvil && part == "game:ingot-copper")
        {
            float surface = Place(Anvil, Floor, Unit);
            if (models.ContainsKey("#ingot1") && models.ContainsKey("#ingot2"))
            {
                int amount = progress < .29f ? 0 : progress < .79f ? 1 : 2;
                if (amount > 0) Place("#ingot"+amount,Floor,Unit);
                if (amount < 2) right = part;
                return;
            }
            int n = progress >= .5f ? 1 : 0;
            if (n == 1) surface = Place(part, surface, .35f);
            Transfer(part, new(x, surface + Height(part,.35f) * .5f, z), Math.Clamp(progress * 2 - n, 0, 1), .35f);
            return;
        }
        switch (step.Motion)
        {
            case "pair": case "assemble": case "join":
                if (step.Motion == "assemble" || step.Motion == "pair" && done)
                    right = done && output != null ? output : models.ContainsKey(Bundle) ? Bundle : b;
                else
                {
                    right = done && output != null ? output : b;
                    left = done && output != null ? null : part;
                }
                break;
            case "fuel":
                int count = (int)tick;
                Place(count == 4 ? output : "game:firepit-construct" + (1 + count), Floor, .76f);
                if (count < 4) right = part;
                break;
            case "split":
                float stump = Place(b, Floor, .53f);
                right = part;
                if (!done) Place(Log, stump, .39f);
                else
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * MathF.Tau / 6;
                        float drop = Math.Clamp((phase - .81f) / .14f, 0, 1);
                        Place(output, Floor + (stump - Floor) * (1 - drop * drop), .23f,
                            .48f * MathF.Cos(a) * drop, .48f * MathF.Sin(a) * drop, a);
                    }
                break;
            case "stack": case "line": case "front":
                bool stack = step.Motion == "stack";
                float size = stack ? .65f : .59f;
                float support = Floor;
                if (b == Chimney) support = Place("game:firepit-cold", Floor, .65f);
                if (b == "archimedes_screw:water-archimedesscrew-straight")
                {
                    size = .53f;
                    support = Place(Screw, Floor, size);
                }
                if (b == "loggingmod:splittinglog-oak") size = .53f;
                float bottom = Place(b, support, size, stack ? 0 : -.16f, stack ? 0 : -.19f);

                float dx = step.Motion == "line" ? .43f : stack ? 0 : -.16f;
                float dz = step.Motion == "front" ? .4f : stack ? 0 : -.19f;
                float goal = stack ? bottom : Floor;
                if (b == "loggingmod:splittinglog-oak") size = .39f;
                Transfer(part, new(x + dx, goal + Height(part, size) / 2, z + dz), smooth, size);
                break;
            case "show":
                Place(b, Floor, 1.02f);
                break;
            case "work":
                if (b == "game:firepit-lit" || b == Anvil)
                {
                    Place(b, Floor, .79f);
                    right = done && output != null ? output : part;
                }
                else
                {
                    Place(done && output != null ? output : b, Floor, b.StartsWith("loggingmod:treetrunk") ? 1.18f : .76f);
                    right = part;
                }
                break;
            default:
                if (b == Soil && output == null) { right = part; break; }
                float surface = b == Soil ? Floor : Place(b, Floor, .77f);
                if (done && output != null) Place(output, surface, output.StartsWith("game:firepit-") ? .76f : .48f);
                else if (output == null && part != null) Transfer(part, new(x, surface + .07f, z), smooth, .29f);
                else if (part != null && !done) Transfer(part, new(x, surface + .06f, z), smooth, .29f);
                break;
        }
    }

    private ItemRenderInfo HeldInfo(string code,bool offhand)
    {
        if (code == null || !models.TryGetValue(code,out var model) || model.Item==null) return null;
        if (!held.TryGetValue((code,offhand),out var info) || info?.ModelRef?.Disposed==true)
        {
            var stack = samples.TryGetValue(code,out var sample) ? sample.Clone() : new ItemStack(model.Item);
            info=api.Render.GetItemStackRenderInfo(new DummySlot(stack),
                offhand ? EnumItemRenderTarget.HandTpOff : EnumItemRenderTarget.HandTp,0);
            held[(code,offhand)]=info;
        }
        return info;
    }

    private void DrawRig(IShaderProgram shader,Action draw)
    {
        var ubo=shader.UBOs["Animation"];
        if (actor.Bytes>ubo.Size) throw new InvalidOperationException("Player exceeds animation buffer");
        try
        {
            ubo.Update(actor.Bones,0,actor.Bytes);
            draw();
        }
        finally
        {
            var original=api.World.Player.Entity.TpAnimManager.Animator;
            if (original!=null && original.MaxJointId*64<=ubo.Size)
                ubo.Update(original.Matrices,0,original.MaxJointId*64);
        }
    }

    private bool actorShaderFailed;
    private bool DrawWorldPlayer(IShaderProgram gui,Matrix4x4 view,Matrix4x4 projection)
    {
        if (actorShaderFailed || worldShaderFailed) return false;
        var program=api.Render.GetEngineShader(EnumShaderProgram.Entityanimated);
        if (program==null) return false;
        var entity=api.World.Player.Entity;
        var pos=LightPosition;
        gui.Stop();
        try
        {
            program.Use();
            try
            {
                viewport.Upload(program,"viewMatrix",view);
                viewport.Upload(program,"projectionMatrix",projection);
                viewport.Upload(program,"modelMatrix",playerWorld);
                program.Uniform("rgbaAmbientIn",api.Render.AmbientColor);
                program.Uniform("rgbaLightIn",api.World.BlockAccessor.GetLightRGBs(pos));
                program.Uniform("rgbaFogIn",api.Render.FogColor);
                program.Uniform("fogMinIn",0f);
                program.Uniform("fogDensityIn",0f);
                program.Uniform("entityId",(int)entity.EntityId);
                program.Uniform("addRenderFlags",0);
                program.Uniform("extraGlow",entity.Properties.Client.GlowLevel);
                program.Uniform("alphaTest",.05f);
                program.Uniform("frostAlpha",0f);
                program.Uniform("glitchEffectStrength",0f);
                program.Uniform("glitchFlicker",0);
                int color=entity.RenderColor;
                program.Uniform("renderColor",((color>>16)&255)/255f,((color>>8)&255)/255f,(color&255)/255f,1f);
                DrawRig(program,()=>api.Render.RenderMultiTextureMesh(actor.Mesh,"entityTex"));
            }
            finally { program.Stop(); }
            if (right==null && left==null) return true;
            var standard=api.Render.PreparedStandardShader(pos.X,pos.Y,pos.Z);
            try
            {
                viewport.Upload(standard,"viewMatrix",view);
                viewport.Upload(standard,"projectionMatrix",projection);
                standard.DontWarpVertices=1;
                standard.FogDensityIn=0;
                standard.FogMinIn=0;
                DrawHeld(right,false);
                DrawHeld(left,true);
                void DrawHeld(string code,bool offhand)
                {
                    var info=HeldInfo(code,offhand);
                    if (info?.ModelRef==null || info.Transform==null) return;
                    var model=models[code];
                    viewport.Upload(standard,"modelMatrix",actor.Hand(offhand,info.Transform)*playerWorld);
                    standard.DamageEffect=info.DamageEffect;
                    standard.AlphaTest=info.AlphaTest;
                    standard.NormalShaded=info.NormalShaded?1:0;
                    standard.OverlayOpacity=0;
                    if (info.OverlayTexture!=null && info.OverlayOpacity>0 && info.InSlot?.Itemstack is { } stack)
                    {
                        var origin=api.Render.GetTextureAtlasPosition(stack);
                        standard.Tex2dOverlay2D=info.OverlayTexture.TextureId;
                        standard.OverlayTextureSize=new(info.OverlayTexture.Width,info.OverlayTexture.Height);
                        standard.BaseTextureSize=new(info.TextureSize.Width,info.TextureSize.Height);
                        standard.BaseUvOrigin=new(origin.x1,origin.y1);
                        standard.OverlayOpacity=info.OverlayOpacity;
                    }
                    var c=Vintagestory.API.MathTools.ColorUtil.GetIncandescenceColorAsColor4f(model.Heat);
                    int glow=Math.Clamp((model.Heat-500)/3,0,255);
                    standard.TempGlowMode=0;
                    standard.RgbaGlowIn=new(c[0],c[1],c[2],glow/255f);
                    standard.ExtraGlow=glow;
                    api.Render.RenderMultiTextureMesh(info.ModelRef,"tex");
                }
            }
            finally { standard?.Stop(); }
            return true;
        }
        catch (Exception ex)
        {
            actorShaderFailed=true;
            api.Logger.Warning("[seraphguide] Player shader fallback: {0}",ex.Message);
            return false;
        }
        finally { gui.Use(); }
    }

    private void DrawPlayer(IShaderProgram shader, Matrix4x4 view, Matrix4x4 projection)
    {
        if (DrawWorldPlayer(shader,view,projection)) return;
        var world=playerWorld*view;
        try
        {
            shader.Uniform("applyAnimation",1);
            DrawRig(shader,()=>DrawMesh(shader,actor.Mesh,world,projection,true,true));
        }
        finally { shader.Uniform("applyAnimation",0); }
        DrawHeld(right,false);
        DrawHeld(left,true);

        void DrawHeld(string code,bool offhand)
        {
            var info=HeldInfo(code,offhand);
            if (info?.ModelRef==null || info.Transform==null) return;
            DrawMesh(shader,info.ModelRef,actor.Hand(offhand,info.Transform)*world,projection,info.ApplyColor,info.NormalShaded);
        }
    }

    private void DrawMesh(IShaderProgram shader, MultiTextureMeshRef mesh, Matrix4x4 world, Matrix4x4 projection,
        bool color, bool shaded)
    {
        shader.Uniform("applyColor", color ? 1 : 0);
        shader.Uniform("normalShaded", shaded ? 1 : 0);
        viewport.Upload(shader, "modelMatrix", world);
        viewport.Upload(shader, "modelViewMatrix", world * projection);
        api.Render.RenderMultiTextureMesh(mesh, "tex2d");
    }
}
