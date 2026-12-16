using System.Collections.Concurrent;
using HarmonyLib;
using Vintagestory.API.Common;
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
    private const string FileName = "seraphguide.json";
    private readonly ICoreServerAPI api;
    private readonly Harmony patches = new("seraphguide.server");
    private readonly bool enabled;
    private readonly long listener;
    private readonly Dictionary<string, Session> sessions = [];
    private static readonly ConcurrentDictionary<EntityPlayer, byte> Protected = new();
    private sealed record Session(EntityPlayer Entity, long Until);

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
        foreach (var type in new[] { typeof(AiTaskBaseTargetable), typeof(AiTaskBaseTargetableR) })
            patches.Patch(AccessTools.Method(type, "CanSensePlayer"),
                prefix: new HarmonyMethod(typeof(BeginnerProtection), nameof(AllowDetection)));
        api.Event.PlayerDisconnect += Disconnect;
        api.Event.PlayerDeath += Died;
        listener = api.Event.RegisterGameTickListener(_ => Expire(), 1000);
    }

    // Skipped bool methods return false. Do not suppress healing or touch game mode.
    internal static bool AllowDamage(EntityPlayer __instance, DamageSource __0) =>
        __0?.Type == EnumDamageType.Heal || !Protected.ContainsKey(__instance);

    internal static bool AllowDetection(EntityPlayer __0) => __0 == null || !Protected.ContainsKey(__0);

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
            if (player.GetModdata(UsedKey) != null) return;
            player.SetModdata(UsedKey, [1]);
            if (!enabled) return;
            Protected.TryAdd(entity, 0);
            entity.WatchedAttributes.SetBool(HiddenKey, true);
        }
        else
        {
            if (!sessions.TryGetValue(uid, out var session)) return;
            if (entity != session.Entity || session.Until <= now)
            {
                End(uid);
                return;
            }
        }
        sessions[uid] = new Session(entity, now + 20000);
    }

    private void Expire()
    {
        if (sessions.Count == 0) return;
        var now = api.World.ElapsedMilliseconds;
        foreach (var (uid, session) in sessions)
            if (session.Until <= now || !session.Entity.Alive) End(uid);
    }

    private void Disconnect(IServerPlayer player) => End(player.PlayerUID);
    private void Died(IServerPlayer player, DamageSource source) => End(player.PlayerUID);
    private void ClearStaleMarker(IServerPlayer player) => player.Entity?.WatchedAttributes.RemoveAttribute(HiddenKey);

    private void End(string uid)
    {
        if (!sessions.Remove(uid, out var session)) return;
        Protected.TryRemove(session.Entity, out _);
        session.Entity.WatchedAttributes.RemoveAttribute(HiddenKey);
    }

    public void Dispose()
    {
        api.Event.PlayerJoin -= ClearStaleMarker;
        if (!enabled) return;
        api.Event.PlayerDisconnect -= Disconnect;
        api.Event.PlayerDeath -= Died;
        api.Event.UnregisterGameTickListener(listener);
        foreach (var uid in sessions.Keys.ToArray()) End(uid);
        patches.UnpatchAll(patches.Id);
    }
}
