using ProtoBuf;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace SeraphSurvivalGuide;

[ProtoContract]
public sealed class TutorialSignal
{
    [ProtoMember(1)] public bool Active { get; set; }
    [ProtoMember(2)] public bool Begin { get; set; }
}

public sealed class GuideSystem : ModSystem
{
    internal const string Channel = "seraphguide";
    private GuideClient client;
    private BeginnerProtection protection;

    public override double ExecuteOrder() => 1.1;

    public override void Start(ICoreAPI api) =>
        api.Network.RegisterChannel(Channel).RegisterMessageType<TutorialSignal>();

    public override void StartServerSide(ICoreServerAPI api)
    {
        protection = new BeginnerProtection(api);
        api.Network.GetChannel(Channel).SetMessageHandler<TutorialSignal>(protection.Receive);
    }

    public override void StartClientSide(ICoreClientAPI api)
    {
        var system = api.ModLoader.GetModSystem<ModSystemTutorial>();
        if (system == null || !system.Tutorials.ContainsKey("firststeps"))
        {
            api.Logger.Warning("[SeraphSurvivalGuide] Official firststeps tutorial unavailable.");
            return;
        }
        client = new GuideClient(api, system);
    }

    internal const string WelcomeMessage = "【生存指南】按 <hk>handbook</hk> 打开手册。<br>" +
        "<a href=\"handbook://tab-tutorial\">查看教程</a><br>" +
        "<a href=\"handbook://seraph-quickstart\">教程目录</a>";

    internal static void ShowClientWelcome(ICoreClientAPI api) => api.ShowChatMessage(WelcomeMessage);

    public override void Dispose()
    {
        client?.Dispose();
        protection?.Dispose();
        base.Dispose();
    }
}
