using System.Runtime.CompilerServices;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace SeraphSurvivalGuide;

internal sealed partial class FormingPreview
{
    // Work only on detached vanilla block entities. No world, inventory or network callbacks.
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "selectedRecipe")]
    private static extern ref ClayFormingRecipe Recipe(BlockEntityClayForm clay);
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnRemove")]
    private static extern bool Cut(BlockEntityClayForm clay, int layer, Vec3i pos, BlockFacing side, int radius);
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnAdd")]
    private static extern bool Add(BlockEntityClayForm clay, int layer, Vec3i pos, int radius);

    private void Clay(bool[,,] mask)
    {
        var clay = new BlockEntityClayForm();
        clay.CreateInitialWorkItem();
        Recipe(clay) = new ClayFormingRecipe { Voxels = mask };
        void Save(Cell at, string action)
        {
            List<Cell> cells = [];
            for (int y = 0; y < 16; y++)
            for (int z = 0; z < 16; z++)
            for (int x = 0; x < 16; x++)
                if (clay.Voxels[x,y,z]) cells.Add(new(x,y,z));
            frames.Add(new(cells.ToArray(), at, action));
        }
        Save(default, "base");
        for (int y = 0; y <= target.Max(c => c.Y); y++)
        for (int z = 0; z < 16; z++)
        for (int x = 0; x < 16; x++)
        {
            var at = new Cell(x,y,z);
            bool add = target.Contains(at);
            if (clay.Voxels[x,y,z] == add) continue;
            bool ok = add ? Add(clay, y, new(x,y,z), 0) : Cut(clay, y, new(x,y,z), BlockFacing.UP, 0);
            if (!ok) throw new InvalidDataException("Invalid clay operation");
            Save(at, add ? "add" : "remove");
        }
    }

    private void Knap(HashSet<Cell> work)
    {
        frames.Add(new([..work], default, "base"));
        // Hit only waste bordering the pattern. Islands detach as soon as their
        // last horizontal connection to the retained stone has been removed.
        IEnumerable<Cell> Neighbors(Cell c) => BlockFacing.HORIZONTALS.Select(f =>
            new Cell(c.X + f.Normali.X, 0, c.Z + f.Normali.Z));
        foreach (var hit in work.Except(target).Where(c => Neighbors(c).Any(target.Contains))
                     .OrderBy(c => Math.Atan2(c.Z - cz, c.X - cx)).ToArray())
        {
            if (!work.Remove(hit)) continue;
            var connected = new HashSet<Cell>(target);
            var queue = new Queue<Cell>(target);
            while (queue.TryDequeue(out var c))
                foreach (var adjacent in Neighbors(c))
                    if (work.Contains(adjacent) && connected.Add(adjacent)) queue.Enqueue(adjacent);
            work.IntersectWith(connected);
            frames.Add(new([..work],hit,"remove"));
        }
    }

    private static IEnumerable<Cell> Metal(byte[,,] voxels)
    {
        for (int y = 5; y >= 0; y--)
        for (int z = 0; z < 16; z++)
        for (int x = 0; x < 16; x++)
            if (voxels[x,y,z] == 1) yield return new(x,y,z);
    }

    private static Frame[] plateFrames;

    private void Plate()
    {
        if (plateFrames != null && target.SetEquals(plateFrames[^1].Cells))
        {
            frames.AddRange(plateFrames);
            return;
        }
        if (target.Count != 81 || target.Any(c => c.Y != 0))
            throw new InvalidDataException("Expected a two-ingot plate");
        BuildPlate();
        plateFrames = frames.ToArray();
    }

    private void BuildPlate()
    {
        var anvil = new BlockEntityAnvil();
        ItemIngot.CreateVoxelsFromIngot(null, ref anvil.Voxels);
        ItemIngot.AddVoxelsFromIngot(ref anvil.Voxels);
        frames.Add(new([..Metal(anvil.Voxels)], default, "base"));
        // Keep the current base intact. Try native heavy hits, then route a top
        // voxel over adjacent supported cells until the game settles it in a gap.
        while (target.Any(c => anvil.Voxels[c.X,c.Y,c.Z] == 0))
        {
            var before = anvil.Voxels;
            var tops = Metal(before).Where(c => c.Y > 0 && (c.Y == 5 || before[c.X,c.Y+1,c.Z] == 0)).ToArray();
            int best = 0;
            Frame hit = null;
            byte[,,] chosen = null;
            foreach (var c in tops)
            {
                anvil.Voxels = (byte[,,])before.Clone();
                anvil.OnHit(new(c.X,c.Y,c.Z));
                var cells = Metal(anvil.Voxels).ToArray();
                if (cells.Length != 84 || cells.Any(v => v.Y == 0 && !target.Contains(v))) continue;
                int gains = cells.Count(v => v.Y == 0 && before[v.X,0,v.Z] == 0);
                if (gains <= best) continue;
                best = gains;
                hit = new(cells, c, "hit");
                chosen = anvil.Voxels;
            }
            if (hit != null)
            {
                anvil.Voxels = chosen;
                frames.Add(hit);
                continue;
            }
            bool placed = false;
            foreach (var start in tops)
            {
                var queue = new Queue<(Cell At, byte[,,] State, List<Frame> Path)>();
                queue.Enqueue((start, before, []));
                HashSet<Cell> visited = [start];
                while (!placed && queue.TryDequeue(out var entry))
                {
                    foreach (var face in BlockFacing.HORIZONTALS)
                    {
                        var at = entry.At;
                        anvil.Voxels = (byte[,,])entry.State.Clone();
                        anvil.OnUpset(new(at.X, at.Y, at.Z), face);
                        if (anvil.Voxels[at.X,at.Y,at.Z] != 0) continue;
                        var cells = Metal(anvil.Voxels).ToArray();
                        if (cells.Length != 84) continue;
                        var next = cells.Single(c => entry.State[c.X,c.Y,c.Z] == 0);
                        if (!visited.Add(next)) continue;
                        var move = new Frame(cells, at, face.Code);
                        if (next.Y > 0)
                            queue.Enqueue((next, anvil.Voxels, [..entry.Path, move]));
                        else if (target.Contains(next))
                        {
                            frames.AddRange(entry.Path);
                            frames.Add(move);
                            placed = true;
                            break;
                        }
                    }
                }
                if (placed) break;
            }
            if (!placed) throw new InvalidDataException("No valid native plate sequence");
        }
        foreach (var c in Metal(anvil.Voxels).Except(target).ToArray())
        {
            anvil.OnSplit(new(c.X,c.Y,c.Z));
            frames.Add(new([..Metal(anvil.Voxels)], c, "split"));
        }
    }
}
