using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.GameContent;

namespace SeraphSurvivalGuide;

// Borrow only the current skin/clothing mesh. Separate poses, time and animation
// metadata let the handbook scrub in either direction while the game is paused.
internal sealed class WorkshopActor
{
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "thirdPersonMeshRef")]
    private static extern ref MultiTextureMeshRef Body(EntityPlayerShapeRenderer renderer);

    private readonly Dictionary<string, AnimationMetaData> tracks = new(StringComparer.OrdinalIgnoreCase);
    private readonly ClientAnimator source;
    private readonly ClientAnimator preview;
    private readonly RunningAnimation action;
    private readonly ElementPose back, neck, forearm, other, thighL, thighR;
    private readonly string motion;
    internal float[] Bones => preview.Matrices;
    internal int Bytes => preview.MaxJointId * 64;
    internal MultiTextureMeshRef Mesh { get; private set; }

    internal static WorkshopActor Get(EntityPlayer player, string motion, WorkshopActor cached)
    {
        if (player?.Properties?.Client?.Renderer is not EntityPlayerShapeRenderer renderer ||
            player.TpAnimManager?.Animator is not ClientAnimator rig ||
            Body(renderer) is not { Disposed: false } mesh) return null;
        if (cached?.source != rig) cached = new WorkshopActor(rig, motion);
        cached.Mesh = mesh;
        return cached;
    }

    internal WorkshopActor(ClientAnimator rig, string motion)
    {
        source = rig;
        this.motion = motion;
        var animations = rig.Animations.Select(a => a.Animation).Where(a => a != null).ToArray();
        preview = new ClientAnimator(() => 1d, animations, rig.RootElements, rig.jointsById) { CalculateMatrices = true };
        back = preview.GetPosebyName("LowerTorso");
        thighL = preview.GetPosebyName("UpperFootL");
        thighR = preview.GetPosebyName("UpperFootR");
        neck = preview.GetPosebyName("Neck");
        forearm = preview.GetPosebyName("LowerArmR");
        other = preview.GetPosebyName("LowerArmL");
        string clip = motion switch
        {
            "knap" => "knap",
            "forge" => "hammerhit",
            "split" or "chop" => "axechop",
            "pair" or "assemble" or "join" => "holdbothhands",
            "work" or "clay" => "interactstaticlong",
            "show" => "idle1",
            _ => "placeblock"
        };
        action = preview.Animations.FirstOrDefault(a => a.Animation.Code == clip)
            ?? preview.Animations.First(a => a.Animation.Code == "idle1");
        var code = action.Animation.Code;
        var meta = new AnimationMetaData { Code = code, Animation = code, AnimationSpeed = 1 };
        meta.Init();
        tracks[code] = meta;
        preview.OnFrame(tracks, 0);
    }

    internal void Pose(float cycle)
    {
        float reach = .5f - .5f * MathF.Cos(MathF.Tau * cycle);
        float lean = motion switch
        {
            "show" => 0, "pair" or "assemble" or "join" => 5,
            "split" or "chop" => 10 + 12 * reach, "forge" => 8,
            "knap" or "clay" or "grid" or "fuel" => 42 + 10 * reach,
            _ => 12 + 12 * reach
        };
        if (back != null) back.degOffZ = lean;
        // Upper legs are children of LowerTorso in the Seraph rig.
        if (thighL != null) thighL.degOffZ = -lean;
        if (thighR != null) thighR.degOffZ = -lean;
        if (neck != null) neck.degOffZ = lean > 30 ? -12 : 8;
        if (motion is "pair" or "assemble" or "join")
        {
            if (forearm != null) forearm.degOffZ = 14 * reach;
            if (other != null) other.degOffZ = -9 * reach;
        }
        action.CurrentFrame = Math.Clamp(cycle, 0, .9999f) * (action.Animation.QuantityFrames - 1);
        action.EasingFactor = 1;
        preview.OnFrame(tracks, 0);
    }

    internal Matrix4x4 Hand(bool left, ModelTransform transform = null)
    {
        var socket = preview.GetAttachmentPointPose(left ? "LeftHand" : "RightHand");
        var joint = MemoryMarshal.Read<Matrix4x4>(MemoryMarshal.AsBytes(socket.AnimModelMatrix.AsSpan()));
        if (transform == null) return joint;
        var point = socket.AttachPoint;
        var t = transform.EnsureDefaultValues();
        const float r = MathF.PI / 180;
        // Same order as EntityShapeRenderer's HandTp/HandTpOff transforms.
        var matrix = new Matrixf()
            .Set(socket.AnimModelMatrix)
            .Translate(t.Origin.X, t.Origin.Y, t.Origin.Z)
            .Scale(t.ScaleXYZ.X, t.ScaleXYZ.Y, t.ScaleXYZ.Z)
            .Translate(point.PosX / 16d + t.Translation.X, point.PosY / 16d + t.Translation.Y, point.PosZ / 16d + t.Translation.Z)
            .Rotate((float)(point.RotationX + t.Rotation.X) * r, (float)(point.RotationY + t.Rotation.Y) * r,
                (float)(point.RotationZ + t.Rotation.Z) * r)
            .Translate(-t.Origin.X, -t.Origin.Y, -t.Origin.Z);
        return MemoryMarshal.Read<Matrix4x4>(MemoryMarshal.AsBytes(matrix.Values.AsSpan()));
    }
}
