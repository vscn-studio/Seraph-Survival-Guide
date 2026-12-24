using System.Collections.Concurrent;
using HarmonyLib;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace SeraphSurvivalGuide;

internal sealed class GuideConfig
{
    public bool BeginnerProtection { get; set; } = true;
}

// The durable marker is consumed at the start. Only this connection's live
// entity can renew the short lease, including after a client config reset.
internal sealed class BeginnerProtection : IDisposable
{
    internal const string UsedKey = "seraphguide:first-run";
    internal const string HiddenKey = "seraphguide-hidden";
    internal const string SecondsKey = "seraphguide-protection-seconds";
    private const long Duration = 30 * 60_000L;
    private const long HeartbeatTimeout = 20_000L;
    private const string FileName = "seraphguide.json";
    private readonly ICoreServerAPI api;
    private readonly Harmony patches = new("seraphguide.server");
    private readonly bool enabled;
    private readonly long listener;
    private readonly Dictionary<string, Session> sessions = [];
    private static readonly ConcurrentDictionary<EntityPlayer, Session> Protected = new();
    private sealed class Session(EntityPlayer entity, IServerWorldAccessor world, long start)
    {
        internal readonly EntityPlayer Entity = entity;
        private readonly long deadline = start + Duration;
        internal long Until = start + HeartbeatTimeout;
        internal bool Active(long now) => Entity.Alive && now < Until && now < deadline;
        internal bool IsActive => Active(world.ElapsedMilliseconds);
        internal void SyncTime(long now) => Entity.WatchedAttributes.SetInt(SecondsKey, (int)((deadline - now + 999) / 1000));
    }

    internal BeginnerProtection(ICoreServerAPI api)
    {
        this.api = api;
        try
        {
            var config = api.LoadModConfig<GuideConfig>(FileName);
            if (config == null) api.StoreModConfig(config = new GuideConfig(), FileName);
            enabled = config.BeginnerProtection;
        }
        catch (Exception e)
        {
            api.Logger.Error("[seraphguide] Invalid protection config. Protection disabled. {0}", e.Message);
        }
        api.Event.PlayerJoin += ClearStaleMarker;
        if (!enabled) return;
        patches.Patch(AccessTools.Method(typeof(EntityPlayer), nameof(EntityPlayer.ShouldReceiveDamage)),
            prefix: new HarmonyMethod(typeof(BeginnerProtection), nameof(AllowDamage)));
        patches.Patch(AccessTools.Method(typeof(Entity), nameof(Entity.ReceiveDamage)),
            prefix: new HarmonyMethod(typeof(BeginnerProtection), nameof(AllowOutgoingDamage)));
        foreach (var type in new[] { typeof(BlockEntityOpenableContainer), typeof(BlockEntityLabeledChest),
            typeof(BlockEntityBarrel), typeof(FurnaceSection) })
            patches.Patch(AccessTools.DeclaredMethod(type, nameof(BlockEntity.OnReceivedClientPacket)),
                prefix: new HarmonyMethod(typeof(BeginnerProtection), nameof(AllowContainerPacket)));
        foreach (var method in new[] { nameof(InventoryBase.Open), nameof(InventoryBase.CanPlayerAccess) })
            patches.Patch(AccessTools.Method(typeof(InventoryBase), method),
                prefix: new HarmonyMethod(typeof(BeginnerProtection), nameof(AllowInventory)));
        foreach (var type in new[] { typeof(AiTaskBaseTargetable), typeof(AiTaskBaseTargetableR) })
            patches.Patch(AccessTools.Method(type, "CanSensePlayer"),
                prefix: new HarmonyMethod(typeof(BeginnerProtection), nameof(AllowDetection)));
        api.Event.PlayerDisconnect += Disconnect;
        api.Event.PlayerDeath += Died;
        api.Event.OnTestBlockAccess += TestAccess;
        api.Event.OnPlayerInteractEntity += Interact;
        listener = api.Event.RegisterGameTickListener(_ => Expire(), 1000);
    }

    // Check the deadline even between cleanup ticks. Only server sessions grant protection.
    private static bool IsProtected(EntityPlayer entity) =>
        entity != null && Protected.TryGetValue(entity, out var session) && session.IsActive;

    // Skipped bool methods return false. Do not suppress healing or touch game mode.
    internal static bool AllowDamage(EntityPlayer __instance, DamageSource __0) =>
        __0?.Type == EnumDamageType.Heal || !IsProtected(__instance);

    private static bool AllowOutgoingDamage(DamageSource __0) =>
        __0?.Type == EnumDamageType.Heal || __0?.GetCauseEntity() is not EntityPlayer attacker || !IsProtected(attacker);

    internal static bool AllowDetection(EntityPlayer __0) => !IsProtected(__0);

    private static void Interact(Entity entity, IPlayer player, ItemSlot slot, Vec3d hit, int mode, ref EnumHandling handling)
    {
        if (mode == (int)EnumInteractMode.Attack && IsProtected(player?.Entity)) handling = EnumHandling.PreventSubsequent;
    }

    // Firepits and crafting surfaces also hold items, but are needed by the first steps.
    private static bool IsStorage(BlockEntity block) =>
        block is BlockEntityOpenableContainer and not BlockEntityFirepit or BlockEntityCrate or BlockEntityBarrel;

    internal static EnumWorldAccessResponse CheckStorage(IWorldAccessor world, BlockSelection selection,
        EnumBlockAccessFlags flags, EnumWorldAccessResponse response) =>
        response == EnumWorldAccessResponse.Granted && selection?.Position != null &&
        (flags & (EnumBlockAccessFlags.Use | EnumBlockAccessFlags.BuildOrBreak)) != 0 &&
        IsStorage(world.BlockAccessor.GetBlockEntity(selection.Position)) ? EnumWorldAccessResponse.DeniedByMod : response;

    private EnumWorldAccessResponse TestAccess(IPlayer player, BlockSelection selection, EnumBlockAccessFlags flags,
        ref string claimant, EnumWorldAccessResponse response) =>
        IsProtected(player?.Entity) ? CheckStorage(api.World, selection, flags, response) : response;

    private static bool AllowContainerPacket(BlockEntity __instance, IPlayer __0, int __1) =>
        __1 == (int)EnumBlockEntityPacketId.Close || !IsStorage(__instance) || !IsProtected(__0?.Entity);

    private static bool AllowInventory(InventoryBase __instance, IPlayer __0) =>
        __instance is InventoryBasePlayer || __instance.Pos == null || !IsProtected(__0?.Entity) ||
        !IsStorage(__0.Entity.World.BlockAccessor.GetBlockEntity(__instance.Pos));

    internal void Receive(IServerPlayer player, TutorialSignal signal)
    {
        if (player == null || signal == null) return;
        var uid = player.PlayerUID;
        if (!signal.Active)
        {
            End(uid);
            return;
        }
        var entity = player.Entity;
        if (entity == null || !entity.Alive) return;
        var now = api.World.ElapsedMilliseconds;
        if (signal.Begin)
        {
            if (sessions.ContainsKey(uid) || player.GetModdata(UsedKey) != null) return;
            player.SetModdata(UsedKey, [1]);
            if (!enabled) return;
            var session = new Session(entity, api.World, now);
            sessions[uid] = session;
            Protected[entity] = session;
            entity.WatchedAttributes.SetBool(HiddenKey, true);
            session.SyncTime(now);
            if (player.InventoryManager is { } manager)
            {
                foreach (var inventory in manager.OpenedInventories.OfType<InventoryBase>().ToArray())
                {
                    if (AllowInventory(inventory, player)) continue;
                    manager.CloseInventory(inventory);
                    api.Network.SendBlockEntityPacket(player, inventory.Pos, (int)EnumBlockEntityPacketId.Close);
                }
            }
        }
        else
        {
            if (!sessions.TryGetValue(uid, out var session)) return;
            if (entity != session.Entity || !session.Active(now))
            {
                End(uid);
                return;
            }
            session.Until = now + HeartbeatTimeout;
        }
    }

    private void Expire()
    {
        if (sessions.Count == 0) return;
        var now = api.World.ElapsedMilliseconds;
        foreach (var (uid, session) in sessions)
        {
            if (!session.Active(now)) End(uid);
            else session.SyncTime(now);
        }
    }

    private void Disconnect(IServerPlayer player) => End(player.PlayerUID);
    private void Died(IServerPlayer player, DamageSource source) => End(player.PlayerUID);
    private void ClearStaleMarker(IServerPlayer player) => ClearMarkers(player.Entity);

    private static void ClearMarkers(EntityPlayer entity)
    {
        entity?.WatchedAttributes.RemoveAttribute(HiddenKey);
        entity?.WatchedAttributes.RemoveAttribute(SecondsKey);
    }

    private void End(string uid)
    {
        if (!sessions.Remove(uid, out var session)) return;
        Protected.TryRemove(session.Entity, out _);
        ClearMarkers(session.Entity);
    }

    public void Dispose()
    {
        api.Event.PlayerJoin -= ClearStaleMarker;
        if (!enabled) return;
        api.Event.PlayerDisconnect -= Disconnect;
        api.Event.PlayerDeath -= Died;
        api.Event.OnTestBlockAccess -= TestAccess;
        api.Event.OnPlayerInteractEntity -= Interact;
        api.Event.UnregisterGameTickListener(listener);
        foreach (var uid in sessions.Keys.ToArray()) End(uid);
        patches.UnpatchAll(patches.Id);
    }
}
