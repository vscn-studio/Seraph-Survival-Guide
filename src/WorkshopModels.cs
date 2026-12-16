using System.Numerics;
using System.Reflection;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace SeraphSurvivalGuide;

internal sealed partial class WorkshopScene
{
    private const float Unit = .76f;
    private const int CopperHeat = 900;
    private const string FullBucket = "#bucket-water";
    private const string Sealed = "#sealed";
    private BlockPos LightPosition => api.World.Player?.Entity?.Pos?.AsBlockPos ?? new BlockPos(0);

    // World meshes retain the game's anchor and aspect ratio. A block placement
    // is measured in blocks, never in multiples of the largest mesh dimension.
    private Model UploadWorld(MeshData data, CollectibleObject obj, float height = 1, int heat = 0)
    {
        if (data?.VerticesCount is not > 0 || data.TextureIds?.Length is not > 0 || data.TextureIndicesCount == 0) return null;
        var mesh = api.Render.UploadMultiTextureMesh(data);
        if (mesh == null) return null;
        uploaded.Add(mesh);
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        for (int i=0;i<data.VerticesCount;i++)
        {
            var p = new Vector3(data.xyz.AsSpan(i*3,3));
            min=Vector3.Min(min,p);
            max=Vector3.Max(max,p);
        }
        return new(mesh, Matrix4x4.CreateTranslation(-.5f,-height/2,-.5f),true,true,obj,height,heat,min,max);
    }

    private Vector3 sceneCenter;
    private float sceneRadius;
    private void MeasureStage()
    {
        if (Missing) return;
        // A fixed envelope for the whole step prevents camera jumps on placement.
        var lo = new Vector3(-1.14f,Floor,-1.14f);
        var hi = new Vector3(1.14f,.8f,1.14f);
        foreach (float phase in new[] {0f,.5f,1f})
        {
            Stage(phase);
            foreach (var obj in objects)
            {
                if (obj.Code==null || !models.TryGetValue(obj.Code,out var model)
                    || model.Min is not Vector3 min || model.Max is not Vector3 max) continue;
                var mat=Transform(obj,model);
                for (int i=0;i<8;i++)
                {
                    var p=Vector3.Transform(new Vector3((i&1)==0?min.X:max.X,(i&2)==0?min.Y:max.Y,(i&4)==0?min.Z:max.Z),mat);
                    lo=Vector3.Min(lo,p);
                    hi=Vector3.Max(hi,p);
                }
            }
        }
        sceneCenter=(hi+lo)/2;
        var span=hi-lo;
        sceneRadius=Math.Max(1,Math.Max(span.Y*.56f,Math.Max(span.X,span.Z)*.39f));
    }

    private static float Top(MeshData data)
    {
        float top = 0;
        for (int i=0;i<data.VerticesCount;i++) top = Math.Max(top,data.xyz[3*i+1]);
        return top;
    }

    private void ResolveModel(string code)
    {
        var selected=example?.Collectible?.Code?.ToString();
        if (!samples.ContainsKey(code) && selected!=null && (step.Base==code || step.Part==code || step.Result==code) &&
            (code==selected || code.EndsWith('*') && selected.StartsWith(code[..^1],StringComparison.Ordinal)))
            samples[code]=example.Clone();
        if (!samples.TryGetValue(code, out var stack))
        {
            var loc = new AssetLocation(code);
            CollectibleObject obj = code.EndsWith('*')
                ? api.World.Collectibles.FirstOrDefault(c => c?.Code != null && !c.IsMissing &&
                    c.Code.ToString().StartsWith(code[..^1], StringComparison.Ordinal))
                : (CollectibleObject)api.World.GetItem(loc) ?? api.World.GetBlock(loc);
            if (obj == null || obj.IsMissing) { Missing = true; return; }
            samples[code] = stack = new ItemStack(obj);
        }
        if (step.Layout == "smith-0" && code == step.Part && stack.Collectible.Code.ToString() == code)
            stack.Collectible.SetTemperature(api.World,stack,CopperHeat);
        if (stack.Block is Block block && !code.StartsWith("#slot") && !code.StartsWith("#result"))
        {
            try
            {
                var data = block switch
                {
                    BlockBarrel barrel => BarrelMesh(barrel,stack),
                    BlockLiquidContainerTopOpened open => open.GenMesh(api,open.GetContent(stack),LightPosition),
                    _ => api.TesselatorManager.GetDefaultBlockMesh(block)?.Clone()
                };
                if (data?.VerticesCount > 0 && UploadWorld(data,block,Top(data)) is { } model)
                {
                    models[code] = model;
                    return;
                }
            }
            catch (Exception e) { api.Logger.Warning("[seraphguide] World mesh {0}: {1}",code,e.Message); }
        }
        var info = api.Render.GetItemStackRenderInfo(new DummySlot(stack.Clone()),EnumItemRenderTarget.Ground,0);
        if (info?.ModelRef == null) { Missing = true; return; }
        var basis = Matrix4x4.CreateTranslation(-.5f,-.5f,-.5f);
        if (info.Transform is { } transform)
        {
            var t = transform.Clone().EnsureDefaultValues();
            const float r = GameMath.DEG2RAD;
            basis = Matrix4x4.CreateTranslation(-t.Origin.X,-t.Origin.Y,-t.Origin.Z)
                * Matrix4x4.CreateRotationX(t.Rotation.X*r)
                * Matrix4x4.CreateRotationZ(t.Rotation.Z*r)
                * Matrix4x4.CreateRotationY(t.Rotation.Y*r)
                * Matrix4x4.CreateScale(t.ScaleXYZ.X,t.ScaleXYZ.Y,t.ScaleXYZ.Z)
                * Matrix4x4.CreateTranslation(5*t.Translation.X,5*t.Translation.Y,5*t.Translation.Z);
        }
        models[code] = new(info.ModelRef,basis,info.ApplyColor,info.NormalShaded,stack.Collectible,.55f,
            step.Layout == "smith-0" && code == step.Part ? CopperHeat : 0);
    }

    private MeshData BarrelMesh(BlockBarrel barrel,ItemStack stack)
    {
        var contents = barrel.GetContents(api.World,stack);
        return barrel.GenMesh(contents?.ElementAtOrDefault(0),contents?.ElementAtOrDefault(1),
            stack.Attributes.GetBool("sealed"))?.Clone();
    }

    private string Sample(string id, ItemStack source, int count)
    {
        var stack = source.Clone();
        stack.StackSize = Math.Max(source.StackSize,count);
        samples[id] = stack;
        Resolve(id);
        return id;
    }

    private string Available(string id,string fallback) => models.ContainsKey(id) ? id : fallback;

    private void PrepareStates()
    {
        void Optional(string key, Func<Model> factory)
        {
            try
            {
                if (factory() is { } model) models[key]=model;
            }
            catch (Exception ex) { api.Logger.Warning("[seraphguide] State {0}: {1}",key,ex.GetBaseException().Message); }
        }
        if (step.Layout is "candles-0" or "candles-2")
        {
            Optional("#cooking",()=>
            {
                if (samples[step.Base].Block is not BlockFirepit fire || samples[step.Props[0]].Block is not BlockCookingContainer pot)
                    return null;
                var cooked = api.World.GetBlock(pot.CodeWithVariant("type","cooked"));
                api.Tesselator.TesselateShape(fire,Shape.TryGet(api,"shapes/block/wood/firepit/lit-wide.json"),out var baseMesh);
                api.Tesselator.TesselateShape(cooked,Shape.TryGet(api,"shapes/block/clay/pot-opened-empty.json"),out var vessel);
                api.Tesselator.TesselateShape(cooked,Shape.TryGet(api,"shapes/block/clay/pot-part-lid.json"),out var lid);
                baseMesh.AddMeshData(vessel.Translate(.001f,1f/16,-.001f));
                baseMesh.AddMeshData(lid.Translate(0,13f/32,0));
                return UploadWorld(baseMesh,fire);
            });
        }
        if (step.Layout is "mill-0" or "mill-1")
        {
            foreach(var part in new[] {"runner","tun","hopper","damsel","shoe"})
                Optional("#"+part,()=>MachinePart(step.Base,"millstone/"+part));
        }
        if (step.Layout is "fruit-0" or "fruit-1" or "sweep-0" or "sweep-1")
        {
            string bed = step.Layout=="sweep-1" ? step.Props[0] : step.Base;
            Optional("#beam",()=>MachinePart(bed,"mill/beam"));
            Optional("#wheel",()=>MachinePart(bed,"mill/runner"));
        }
        if (step.Layout is "press-0" or "press-1")
        {
            foreach (var part in new[] {"frame","beam","keys","foot","wheel"})
                Optional("#press-"+part,()=>MachinePart(step.Base,"press/"+part));
        }
        if (samples.TryGetValue(Bucket,out var bucket) && bucket.Block is BlockLiquidContainerTopOpened container)
        {
            foreach (var (id, litres) in new[] { (FullBucket,container.CapacityLitres), ("#half-water",container.CapacityLitres/2) })
            {
                Optional(id, () =>
                {
                    var water = Liquid("game:waterportion",litres);
                    if (water == null) return null;
                    var clone = bucket.Clone();
                    container.SetContent(clone,water);
                    samples[id]=clone;
                    return UploadWorld(container.GenMesh(api,water,LightPosition),container,models[Bucket].Height);
                });
            }
        }
        if (samples.TryGetValue("game:barrel",out var barrelStack) && barrelStack.Block is BlockBarrel barrel)
        {
            Optional(Sealed,()=>UploadWorld(barrel.GenMesh(null,null,true).Clone(),barrel,models["game:barrel"].Height));
            if (step.Layout=="glaze-1")
            {
                Optional("#glaze",()=>UploadWorld(barrel.GenMesh(null,Liquid(step.Part,3),false).Clone(),barrel,models["game:barrel"].Height));
                Optional("#glazed",()=>UploadWorld(barrel.GenMesh(samples[step.Result].Clone(),null,false).Clone(),barrel,models["game:barrel"].Height));
            }
        }
        if (step.Layout == "smith-0")
        {
            foreach (int n in new[] {1,2})
                Optional("#ingot"+n,()=>
                {
                    var metal = new byte[16,6,16];
                    ItemIngot.CreateVoxelsFromIngot(api,ref metal);
                    if (n==2) ItemIngot.AddVoxelsFromIngot(ref metal);
                    var stack = new ItemStack(api.World.GetItem(new AssetLocation("game:workitem-copper")));
                    stack.Attributes.SetBytes("voxels",BlockEntityAnvil.serializeVoxels(metal));
                    return UploadWorld(ItemWorkItem.GenMesh(api,stack,metal),stack.Item,1,CopperHeat);
                });
        }
        if (step.Layout?.StartsWith("filter-")==true && samples.GetValueOrDefault(Filter)?.Block != null)
        {
            Optional("#pipe",()=>Treatment("Pipe",0,0));
            Optional("#basin",()=>Treatment("Drain",0,0));
            for(int n=0;n<=3;n++) Optional("#filter"+n,()=>Treatment("Filter",n,0));
            if (step.Layout == "filter-fill")
                foreach(int n in new[]{5,10}) Optional("#water"+n,()=>Treatment("Filter",3,n));
        }
    }

    private sealed class MillTexture(ICoreClientAPI client, TextureAtlasPosition stone, TextureAtlasPosition iron) : ITexPositionSource
    {
        public Size2i AtlasSize => client.BlockTextureAtlas.Size;
        public TextureAtlasPosition this[string key] => key=="iron" ? iron??stone : stone;
    }

    private Model MachinePart(string code, string path)
    {
        if (samples.GetValueOrDefault(code)?.Block is not { } block) return null;
        var shape=Shape.TryGet(api,new AssetLocation("cottageindustry:shapes/block/"+path+".json"));
        if (shape==null) return null;
        MeshData data;
        if (path=="mill/runner")
        {
            var stone = api.World.GetItem(new AssetLocation("cottageindustry:millstone-granite"));
            api.BlockTextureAtlas.GetOrInsertTexture(stone.Textures["rock"].Base,out _,out var rock);
            api.BlockTextureAtlas.GetOrInsertTexture(new AssetLocation("game:block/metal/sheet/iron1"),out _,out var iron);
            if (rock==null) return null;
            api.Tesselator.TesselateShape("seraphguide-mill",shape,out data,new MillTexture(api,rock,iron));
        }
        else api.Tesselator.TesselateShape(block,shape,out data);
        return UploadWorld(data,block);
    }

    private ItemStack Liquid(string code,float litres)
    {
        var item = api.World.GetItem(new AssetLocation(code));
        if (item == null) return null;
        var liquid = new ItemStack(item);
        var props = BlockLiquidContainerBase.GetContainableProps(liquid);
        if (props == null) return null;
        liquid.StackSize = (int)Math.Round(litres*props.ItemsPerLitre);
        return liquid;
    }

    // Use the installed mod's interior surfaces and fluid levels. The detached
    // block entity is never initialized, placed, ticked or sent to the server.
    private Model Treatment(string kind,int layers,int litres)
    {
        var block = api.World.GetBlock(new AssetLocation("vsslssmod:watertreatment"));
        var type = block?.GetType().Assembly.GetType("Seraph.World.BlockEntityWaterTreatment");
        if (type == null) return null;
        const BindingFlags flags = BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
        var entity = (BlockEntity)Activator.CreateInstance(type);
        entity.Block=block;
        entity.Pos=LightPosition;
        entity.Api=api;
        var slots = (Array)type.GetProperty("Slots",flags).GetValue(entity);
        var slot = slots.GetValue(0);
        PropertyInfo Field(string name) => slot.GetType().GetProperty(name,flags);
        Field("Kind").SetValue(slot,Enum.Parse(Field("Kind").PropertyType,kind));
        Field("Direction").SetValue(slot,1);
        string[] names = ["Gravel","Charcoal","Cloth"];
        for (int i=0;i<layers;i++)
        {
            var material = samples[step.Props[3+i]];
            var field = Field(names[i]);
            field.SetValue(slot,Activator.CreateInstance(field.PropertyType,material.Collectible.Code.ToString(),material.Class,i==1?2:1));
        }
        if (litres>0)
        {
            var batch = Activator.CreateInstance(Field("Water").PropertyType);
            batch.GetType().GetProperty("VolumeL").SetValue(batch,(double)litres);
            Field("Water").SetValue(slot,batch);
        }
        var parts = (MeshData[])type.GetMethod("BuildMeshes",flags).Invoke(entity,[api.Tesselator]);
        if (parts.Length==0) return null;
        foreach (var part in parts.Skip(1)) parts[0].AddMeshData(part);
        return UploadWorld(parts[0],block,.5f);
    }
}
