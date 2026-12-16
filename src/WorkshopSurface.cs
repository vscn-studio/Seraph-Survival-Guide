using System.Numerics;
using System.Runtime.InteropServices;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.GameContent;

namespace SeraphSurvivalGuide;

internal sealed partial class WorkshopScene
{
    // A display without world registration. Use vanilla shape/atlas handling
    // and the same transform key as the installed RKN surface.
    private sealed class SurfaceDisplay : BlockEntityDisplay
    {
        public override InventoryBase Inventory => null;
        public override string InventoryClassName => "seraphguide-preview";
        public override string AttributeTransformCode => "craftingIngredientTransform";
        protected override float[][] genTransformationMatrices() => [];
        internal SurfaceDisplay(ICoreClientAPI client,Block block)
        {
            Api = capi = client;
            Block = block;
            Pos = client.World.Player.Entity.Pos.AsBlockPos;
        }

        internal MeshData TransformCustom(ItemSlot slot, MeshData source)
        {
            var data=source.Clone();
            applyDefaultTranforms(slot.Itemstack,data);
            return data;
        }

        internal MeshData Build(ItemSlot slot)
        {
            var stack = slot.Itemstack;
            var shape = stack.Collectible.Attributes?["displayedShape"].AsObject<CompositeShape>(null,stack.Collectible.Code.Domain);
            MeshData data = null;
            if (shape!=null)
                data=capi.TesselatorManager.CreateMesh("seraphguide surface",shape,(asset,name)=>
                    new ContainedTextureSource(capi,capi.BlockTextureAtlas,asset.Textures,stack.Collectible.Code.ToString()))?.Clone();
            else
                data=stack.Collectible.GetCollectibleInterface<IContainedMeshSource>()?.GenMesh(slot,capi.BlockTextureAtlas,Pos)?.Clone();
            data ??= getDefaultMesh(stack);
            applyDefaultTranforms(stack,data);
            return data;
        }
    }

    private void PrepareSurface()
    {
        if (!Rkn) return;
        var surface = api.World.GetBlock(new AssetLocation("rkncrafting:craftingsurface"));
        var renderer = surface?.GetType().Assembly.GetType("RknCrafting.Entities.CraftingItemRenderer");
        var transforms = renderer?.GetMethod("GenTransformationMatrices");
        if (transforms == null) return;
        try
        {
            var display = new SurfaceDisplay(api,surface);
            var inventory = new InventoryGeneric(9,"seraphguide-preview",api);
            var data = new Dictionary<ItemSlot,MeshData>();
            var indices = new List<int>();
            foreach(var cell in grid)
            {
                var index = 4+Math.Sign(cell.Center.X)+3*Math.Sign(cell.Center.Z);
                indices.Add(index);
                var slot = inventory[index];
                slot.Itemstack = samples[cell.Code].Clone();
                try
                {
                    if (slot.Itemstack.Block is BlockCrate or BlockGenericTypedContainer &&
                        renderer.GetMethod("GenCustomMesh")?.Invoke(null,[api,slot.Itemstack]) is MeshData custom)
                        data[slot] = display.TransformCustom(slot,custom);
                    else data[slot]=display.Build(slot);
                }
                catch (Exception ex)
                {
                    api.Logger.Warning("[seraphguide] Surface ingredient {0}: {1}",slot.Itemstack.Collectible.Code,ex.GetBaseException().Message);
                    slot.Itemstack=null;
                    data[slot]=null;
                }
            }
            System.Func<ItemSlot,MeshData> fetch = slot=>data[slot];
            var matrices = (float[][])transforms.Invoke(null,[inventory,display.AttributeTransformCode,false,surface,fetch]);
            for(int i=0;i<indices.Count;i++)
            {
                var slot = inventory[indices[i]];
                var cell = grid[i];
                if (slot.Empty || data[slot]==null) continue;
                var mesh = UploadWorld(data[slot],slot.Itemstack.Collectible);
                if (mesh == null) continue;
                var matrix = MemoryMarshal.Read<Matrix4x4>(MemoryMarshal.AsBytes(matrices[indices[i]].AsSpan()));
                var origin = cell.Center + new Vector3(.5f,0,.5f);
                models[cell.Code] = mesh with { Basis = matrix * Matrix4x4.CreateTranslation(-origin) };
                grid[i] = cell with { Size=1, Tilt=0 };
            }
        }
        catch (Exception e) { api.Logger.Warning("[seraphguide] Surface display: {0}",e.GetBaseException().Message); }
    }
}
