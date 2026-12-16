using System.Numerics;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace SeraphSurvivalGuide;

// Only the preview mesh is ours. Recipe masks and block atlas textures belong to the client.
internal sealed partial class FormingPreview : IDisposable
{
    internal readonly record struct Cell(int X, int Y, int Z);
    internal sealed record Frame(Cell[] Cells, Cell Contact, string Action);
    internal int Count => frames.Count;
    private readonly List<Frame> frames;
    private readonly TextureAtlasPosition texture;
    private readonly string mode;
    private ItemStack metal;
    internal MultiTextureMeshRef Outline { get; private set; }
    private readonly HashSet<Cell> target;
    private readonly float cx, cz, pitch;
    internal Frame FrameAt(int i) => frames[Math.Clamp(i, 0, Count - 1)];
    internal float Pitch => pitch;
    internal float Scale => 1 / (pitch * 16);
    internal Vector3 Focus(int i) => Point(FrameAt(i).Contact);
    internal float BaseOffset => .12f + pitch * .5f;
    private int uploaded = -1;
    internal MultiTextureMeshRef Mesh { get; private set; }

    internal static FormingPreview Load(ICoreClientAPI api, SceneStep step)
    {
        IEnumerable<LayeredVoxelRecipe> recipes = step.Motion switch
        {
            "knap" => api.GetKnappingRecipes(),
            "forge" => api.GetSmithingRecipes(),
            _ => api.GetClayformingRecipes()
        };
        var mask = recipes.FirstOrDefault(r => r.Output?.ResolvedItemstack?.Collectible.Code.ToString() == step.Result)?.Voxels;
        var item = api.World.GetItem(new AssetLocation(step.Base));
        if (mask == null || item == null) return null;
        if (step.Motion == "forge")
            return new(step.Motion,mask,null) { metal = new ItemStack(api.World.GetItem(new AssetLocation("game:workitem-copper"))) };
        bool clay = step.Motion == "clay";
        var block = api.World.GetBlock(new AssetLocation(clay ? "game:clayform" : "game:knappingsurface"));
        string material = clay ? "clayworkitem-" + item.Variant["type"] : item.FirstCodePart(1) ?? item.FirstCodePart();
        return new(step.Motion,mask,api.BlockTextureAtlas.GetPosition(block,material));
    }

    internal FormingPreview(string mode, bool[,,] mask, TextureAtlasPosition texture)
    {
        this.texture = texture;
        this.mode = mode;
        target = [];
        HashSet<Cell> work = [];
        for (int y = 0; y < mask.GetLength(1); y++)
        for (int z = 0; z < mask.GetLength(2); z++)
        for (int x = 0; x < mask.GetLength(0); x++)
        {
            var cell = new Cell(x,y,z);
            if (mask[x,y,z]) target.Add(cell);
            if (mode == "knap" && y == 0 && x is >= 3 and < 13 && z is >= 3 and < 13)
                work.Add(cell);
        }
        if (target.Count is 0 or > 512 || mode == "knap" && !target.IsSubsetOf(work))
            throw new InvalidDataException("Unexpected forming pattern");
        var all = work.Union(target).ToArray();
        cx = cz = 7.5f;
        pitch = 1.42f / Math.Max(8, 1 + Math.Max(all.Max(c => c.X) - all.Min(c => c.X), all.Max(c => c.Z) - all.Min(c => c.Z)));
        frames = [];
        if (mode == "knap") Knap(work);
        else if (mode == "forge") Plate();
        else Clay(mask);
        if (!target.SetEquals(frames[^1].Cells)) throw new InvalidDataException("Preview differs from active recipe");
    }

    internal Frame At(float t) => frames[(int)(Math.Clamp(t, 0, 1) * (frames.Count - 1))];

    private Vector3 Point(Cell c) => new((c.X - cx) * pitch, c.Y * pitch - .12f, (c.Z - cz) * pitch);

    internal void Update(ICoreClientAPI api, int index)
    {
        index = Math.Clamp(index, 0, Count - 1);
        var frame = frames[index];
        if (index == uploaded) return;
        var data = Geometry(api,frame);
        var next = api.Render.UploadMultiTextureMesh(data);
        Mesh?.Dispose();
        Mesh = next;
        Outline?.Dispose();
        Outline = null;
        if (index+1 < Count)
        {
            var current = frame.Cells.ToHashSet();
            int layer = frames[index+1].Contact.Y;
            var outline = new MeshData(24,36,withNormals:false,withUv:false,withRgba:true,withFlags:false);
            outline.SetMode(EnumDrawMode.Lines);
            foreach (var c in current.Except(target).Concat(target.Except(current)))
            {
                if (mode=="clay" && c.Y != layer) continue;
                string key = mode == "forge" ? (target.Contains(c)?"anvilColorGreen":"anvilColorRed")
                    : (target.Contains(c)?"voxelColorGreen":"voxelColorOrange");
                var box = LineMeshUtil.GetCube(api.ColorPreset.GetColor(key));
                var center = Point(c);
                for (int i=0;i<box.VerticesCount;i++)
                {
                    box.xyz[i*3] = center.X + box.xyz[i*3]*pitch*.505f;
                    box.xyz[i*3+1] = center.Y + box.xyz[i*3+1]*pitch*.505f;
                    box.xyz[i*3+2] = center.Z + box.xyz[i*3+2]*pitch*.505f;
                }
                outline.AddMeshData(box);
            }
            if (outline.VerticesCount>0) Outline = new([api.Render.UploadMesh(outline)],[data.TextureIds[0]]);
        }
        uploaded=index;
    }

    private MeshData Geometry(ICoreClientAPI api,Frame frame)
    {
        if (mode=="forge")
        {
            var voxels = new byte[16,6,16];
            foreach(var c in frame.Cells) voxels[c.X,c.Y,c.Z]=1;
            var mesh = ItemWorkItem.GenMesh(api,metal,voxels);
            // The native mesh includes the anvil's 10/16 block work height.
            for(int i=0;i<mesh.VerticesCount;i++)
            {
                mesh.xyz[i*3]=(mesh.xyz[i*3]-.5f)*16*pitch;
                mesh.xyz[i*3+1]=(mesh.xyz[i*3+1]-.625f)*16*pitch-BaseOffset;
                mesh.xyz[i*3+2]=(mesh.xyz[i*3+2]-.5f)*16*pitch;
            }
            return mesh;
        }
        // Same block atlas sampling as ClayFormRenderer and KnappingRenderer.
        // Build locally because constructing KnappingRenderer registers world callbacks.
        var atlas=api.BlockTextureAtlas;
        var result=new MeshData(frame.Cells.Length*24,frame.Cells.Length*36);
        var cube=CubeMeshUtil.GetCube();
        CubeMeshUtil.SetXyzFacesAndPacketNormals(cube);
        Array.Fill(cube.Rgba,(byte)255);
        for(int i=0;i<6;i++) cube.AddTextureId(texture.atlasTextureId);
        foreach(var c in frame.Cells)
        {
            var tile=cube.Clone();
            var point=Point(c);
            for(int i=0;i<tile.VerticesCount;i++)
            {
                tile.xyz[3*i]=point.X+cube.xyz[3*i]*pitch*.5f;
                tile.xyz[3*i+1]=point.Y+cube.xyz[3*i+1]*pitch*.5f;
                tile.xyz[3*i+2]=point.Z+cube.xyz[3*i+2]*pitch*.5f;
                tile.Uv[2*i]=texture.x1+((c.X+4*c.Y)%16+cube.Uv[2*i])*2/atlas.Size.Width-atlas.SubPixelPaddingX;
                tile.Uv[2*i+1]=texture.y1+(c.Z+cube.Uv[2*i+1])*2/atlas.Size.Height-atlas.SubPixelPaddingY;
            }
            result.AddMeshData(tile);
        }
        return result;
    }

    public void Dispose()
    {
        Mesh?.Dispose();
        Outline?.Dispose();
        Mesh = Outline = null;
        uploaded = -1;
    }
}
