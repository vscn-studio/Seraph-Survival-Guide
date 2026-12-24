using System.Runtime.CompilerServices;
using Vintagestory.API.Client;
using Vintagestory.API.Config;
using Vintagestory.API.Common;
using Vintagestory.GameContent;

namespace SeraphSurvivalGuide;

internal sealed class GuidePreference
{
    public bool Resume { get; set; }
    public bool Hidden { get; set; }
}

internal sealed class GuideClient : IDisposable
{
    internal readonly ICoreClientAPI Api;
    private readonly ModSystemTutorial system;
    private readonly ModSystemSurvivalHandbook handbook;
    private readonly GuideBook book;
    private readonly long listener;
    private readonly ChineseTextLayout textLayout = new();
    private readonly TutorialProtection tutorialProtection;
    internal TutorialCatalog Courses { get; private set; }
    private bool firstRun;
    private bool protectionConfirmed;
    private long nextHeartbeat;
    private string filename;
    private GuidePreference preference;
    private int readyTicks;
    private long restartUntil;
    internal bool Confirming => Api.ElapsedMilliseconds < restartUntil;
    private bool initialized;
    private ITutorial Tutorial => system.Tutorials["firststeps"];
    private HudTutorial Hud => Api.Gui.LoadedGuis.OfType<HudTutorial>().FirstOrDefault();
    internal bool Active => system.CurrentTutorial == "firststeps";
    internal bool IsActive(string code) => system.CurrentTutorial == code;
    internal bool Showing => Hud?.IsOpened() == true;
    internal bool Finished => Tutorial.Complete;
    internal string Progress => T("course") + "　" + ((PackFirstSteps)Tutorial).ProgressText;
    internal string Domain => HasMod("seraphguidepackage") ? "seraphguidepackage" : "seraphguide";
    internal string T(string key, params object[] args) =>
        Lang.GetIfExists(Domain + ":" + key, args) ?? Lang.Get("seraphguide:" + key, args);
    internal bool HasMod(string id) => Api.ModLoader?.GetMod(id) != null;

    internal GuideClient(ICoreClientAPI api, ModSystemTutorial system)
    {
        Api = api;
        textLayout.Apply();
        this.system = system;
        system.Tutorials["firststeps"] = new PackFirstSteps(api, this);
        // The server's item and block registries are not ready at StartClientSide.
        if (HasMod("seraphguidepackage")) api.Event.BlockTexturesLoaded += RegisterCourses;
        tutorialProtection = new TutorialProtection(this);
        book = new GuideBook(this);
        handbook = api.ModLoader.GetModSystem<ModSystemSurvivalHandbook>();
        handbook.OnInitCustomPages += book.AddPages;
        api.Event.HotkeysChanged += BindingsChanged;
        api.Event.ChatMessage += ChatMessage;
        api.Event.KeyDown += OnKey;
        api.Event.MouseDown += OnMouse;
        api.Event.OnTestBlockAccess += TestAccess;
        listener = api.Event.RegisterGameTickListener(Tick, 500);
    }

    private void RegisterCourses()
    {
        if (Courses != null) return;
        var chapters = Api.Assets.Get("seraphguidepackage:config/chapters.json").ToObject<Chapter[]>();
        Courses = new TutorialCatalog(Api, chapters);
        Courses.Register(system, this);
    }

    private readonly HashSet<string> usedBindings = [];
    private TutorialStepBase highlightedStep;

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "hotkey")]
    private static extern ref HotKey Binding(HotkeyComponent component);

    internal void Highlight(TutorialStepBase step, RichTextComponentBase[] parts)
    {
        if (highlightedStep != step) return;
        foreach (var cap in parts.OfType<HotkeyComponent>())
            if (usedBindings.Contains(Binding(cap)?.Code))
                cap.Font = cap.Font.Clone().WithColor([.6, 1, .6, 1]);
    }

    private void OnKey(KeyEvent e) => RecordBinding(e.KeyCode);
    private void OnMouse(MouseEvent e) => RecordBinding(240 + (int)e.Button);

    // Input acknowledgement only. Crafting steps still require the actual output.
    private void RecordBinding(int key)
    {
        if (!Active || key <= 0 || !Api.Input.MouseGrabbed) return;
        var step = ((PackFirstSteps)Tutorial).Current;
        if (step is null or PracticeStep or TutorialStepPressHotkeys) return;
        if (highlightedStep != step)
        {
            highlightedStep = step;
            usedBindings.Clear();
        }
        var keys = Api.Input.KeyboardKeyStateRaw;
        bool Down(int k) => k > 0 && (key == k || k < keys.Length && keys[k]);
        bool changed = false;
        foreach (var name in ActionKeys)
        {
            if (usedBindings.Contains(name) || Api.Input.GetHotKeyByCode(name)?.CurrentMapping is not { } m ||
                m.KeyCode != key || m.SecondKeyCode is > 0 && !Down(m.SecondKeyCode.Value) ||
                m.Ctrl && !Down((int)GlKeys.LControl) && !Down((int)GlKeys.RControl) ||
                m.Shift && !Down((int)GlKeys.LShift) && !Down((int)GlKeys.RShift) ||
                m.Alt && !Down((int)GlKeys.LAlt) && !Down((int)GlKeys.RAlt)) continue;
            if (Lang.Get(step.text, 1).Contains("<hk>" + name + "</hk>")) changed |= usedBindings.Add(name);
        }
        if (changed && Showing) Hud.loadHud(Tutorial.PageCode);
    }

    private static readonly string[] ActionKeys = ["shift", "secondarymouse", "primarymouse", "fliphandslots",
        "hotbarslot11", "hotbarslot12", "hotbarslot13", "hotbarslot14", "rkncrafting.start", "toolmodeselect"];
    private int? bindingsHash;

    // The settings menu only raises HotkeysChanged for certain modifier edits in 1.22.
    internal static int MappingHash(IEnumerable<HotKey> hotkeys)
    {
        var hash = new HashCode();
        foreach (var key in hotkeys)
        {
            if (key.CurrentMapping is not { } m) continue;
            hash.Add(key.Code);
            hash.Add(m.KeyCode);
            hash.Add(m.SecondKeyCode);
            hash.Add(m.Ctrl);
            hash.Add(m.Alt);
            hash.Add(m.Shift);
        }
        return hash.ToHashCode();
    }

    private void BindingsChanged()
    {
        usedBindings.Clear();
        bindingsHash = MappingHash(Api.Input.HotKeys.ValuesOrdered);
        if (Active) Hud?.loadHud(Tutorial.PageCode);
        Refresh();
    }

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "onStateUpdate")]
    private static extern void Update(ModSystemTutorial tutorial, ActionBoolReturn<TutorialStepBase> callback);

    private void ChatMessage(int groupId, string message, EnumChatType type, string data)
    {
        if (type != EnumChatType.Notification || !Active || ((PackFirstSteps)Tutorial).Current is not PracticeStep) return;
        Update(system, step => step is PracticeStep lesson && lesson.DrinkMessage(message,
            Lang.GetIfExists("vsslssmod:world-drink-start"), Lang.GetIfExists("vsslssmod:world-drink-result", "{0}", "{1}")));
    }

    private void CheckControls()
    {
        if (((PackFirstSteps)Tutorial).Current is not TutorialStepPressHotkeys) return;
        var controls = Api.World.Player.Entity?.Controls;
        if (controls == null) return;
        Update(system, step =>
        {
            bool changed = false;
            void Check(bool active, string key)
            {
                if (active) changed |= step.OnHotkeyPressed(key, null);
            }
            Check(controls.Forward, "walkforward");
            Check(controls.Backward, "walkbackward");
            Check(controls.Left, "walkleft");
            Check(controls.Right, "walkright");
            Check(controls.Jump, "jump");
            Check(controls.Sneak, "sneak");
            Check(controls.Forward && controls.Sprint, "sprint");
            foreach (var gui in Api.Gui.OpenedGuis)
                if (gui.ToggleKeyCombinationCode is "inventorydialog" or "characterdialog")
                    Check(true, gui.ToggleKeyCombinationCode);
            return changed;
        });
    }

    private void Tick(float dt)
    {
        textLayout.Apply();
        if (!Api.PlayerReadyFired || Api.World.Player == null) return;
        int hash = MappingHash(Api.Input.HotKeys.ValuesOrdered);
        if (bindingsHash.HasValue && bindingsHash != hash) BindingsChanged();
        bindingsHash = hash;
        if (initialized)
        {
            if (Active && !Finished) CheckControls();
            if (Active && Finished) StopActive(system);
            if (!Active) EndProtection();
            UpdateProtection();
            if (firstRun && Api.ElapsedMilliseconds >= nextHeartbeat) SendSignal(true);
            if (preference.Resume != Active)
            {
                preference.Resume = Active;
                preference.Hidden = false;
                Save();
            }
            if (restartUntil != 0 && !Confirming)
            {
                restartUntil = 0;
                Refresh();
            }
            return;
        }

        if (Hud == null || !Ready(Api.Gui.OpenedGuis, ref readyTicks)) return;
        var key = PackFirstSteps.PlayerKey(Api);
        if (key == null || system.CurrentTutorial != null && !Active) return;
        filename = "seraph-guide-" + key + ".json";
        try { preference = Api.LoadModConfig<GuidePreference>(filename); }
        catch (Exception e) { Api.Logger.Warning("[seraphguide] " + e.Message); }
        Tutorial.Load();
        initialized = true;
        bool fresh = preference == null;
        preference ??= new GuidePreference { Resume = true };
        if (!Active && preference.Resume && !Finished)
        {
            if (fresh) GuideSystem.ShowClientWelcome(Api);
            system.StartTutorial("firststeps");
            if (preference.Hidden) Hud?.TryClose();
            firstRun = fresh && Tutorial.Progress == 0;
            if (firstRun) SendSignal(true, true);
        }
        preference.Resume = Active && !Finished;
        Save();
    }

    internal int ProtectionSeconds => Api.World.Player?.Entity?.WatchedAttributes.GetInt(BeginnerProtection.SecondsKey) ?? 0;

    // Mirror the server denial before the client opens a container dialog.
    private EnumWorldAccessResponse TestAccess(IPlayer player, BlockSelection selection, EnumBlockAccessFlags flags,
        ref string claimant, EnumWorldAccessResponse response) =>
        player == Api.World.Player && ProtectionSeconds > 0
            ? BeginnerProtection.CheckStorage(Api.World, selection, flags, response) : response;

    internal void UpdateProtection()
    {
        if (!Active) return;
        int seconds = ProtectionSeconds;
        if (seconds > 0) protectionConfirmed = true;
        else if (protectionConfirmed) firstRun = false;

        var hud = Hud;
        if (hud?.IsOpened() != true || hud.SingleComposer?.GetRichtext("richtext") is not { } rich) return;
        var notice = rich.Components.OfType<ProtectionNotice>().FirstOrDefault();
        if ((seconds > 0) != (notice != null)) hud.loadHud(Tutorial.PageCode);
        else if (notice != null && notice.Seconds != seconds)
        {
            notice.SetTime(seconds);
            rich.RecomposeText();
        }
    }

    private void SendSignal(bool active, bool begin = false)
    {
        nextHeartbeat = Api.ElapsedMilliseconds + 5000;
        var channel = Api.Network.GetChannel(GuideSystem.Channel);
        if (channel?.Connected == true)
            channel.SendPacket(new TutorialSignal { Active = active, Begin = begin });
    }

    internal void EndProtection()
    {
        if (!firstRun) return;
        firstRun = false;
        SendSignal(false);
    }

    internal static bool Ready(IEnumerable<GuiDialog> dialogs, ref int ticks)
    {
        if (dialogs.Any(g => g.DialogType == EnumDialogType.Dialog &&
            (g.CaptureAllInputs() || (g.PrefersUngrabbedMouse && g.Focused))))
        {
            ticks = 0;
            return false;
        }
        return ++ticks >= 4;
    }

    private void Save()
    {
        if (filename != null && preference != null) Api.StoreModConfig(preference, filename);
    }

    private void CloseHandbook()
    {
        foreach (var dialog in Api.Gui.OpenedGuis.OfType<GuiDialogSurvivalHandbook>().ToArray())
            dialog.TryClose();
    }

    internal void Start(bool restart = false)
    {
        initialized = true;
        if (restart) { highlightedStep = null; usedBindings.Clear(); }
        filename ??= "seraph-guide-" + PackFirstSteps.PlayerKey(Api) + ".json";
        restartUntil = 0;
        CloseHandbook();
        preference ??= new GuidePreference();
        preference.Resume = true;
        preference.Hidden = false;
        Save();
        system.StartTutorial("firststeps", restart);
    }

    // Same internal operation as the game's Stop Tutorial button in 1.22.7.
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "StopActiveTutorial")]
    private static extern void StopActive(ModSystemTutorial tutorial);

    internal void Advance(TutorialStepBase expected, string code = "firststeps")
    {
        if (!IsActive(code)) return;
        var tutorial = system.Tutorials[code];
        // GetTutorialSteps returns fresh display wrappers. Buttons capture the underlying step.
        var current = tutorial switch
        {
            PackFirstSteps first => first.Current,
            FieldTutorial field => field.Current,
            _ => null
        };
        if (current == null || !ReferenceEquals(current, expected)) return;
        tutorial.Skip(1);
        if (tutorial.Complete) StopActive(system);
        else Hud?.loadHud(tutorial.PageCode);
        Refresh();
    }

    internal void StartCourse(string code)
    {
        if (IsActive(code))
        {
            StopActive(system);
            Refresh();
            return;
        }
        if (code == "firststeps") { Start(Finished); return; }
        if (Courses?.ForCode(code) is not { } course) return;
        initialized = true;
        ((ITutorial)course).Load();
        CloseHandbook();
        system.StartTutorial(code, course.Complete);
    }
    internal void Toggle()
    {
        if (!Active) return;
        if (Showing) Hud?.TryClose();
        else
        {
            Hud?.TryOpen();
            Hud?.loadHud(Tutorial.PageCode);
        }
        if (preference != null) preference.Hidden = !Showing;
        Save();
        Refresh();
    }

    internal void ConfirmRestart()
    {
        if (Confirming)
        {
            restartUntil = 0;
            Start(true);
            return;
        }
        restartUntil = Api.ElapsedMilliseconds + 5000;
        Refresh();
    }

    private void Refresh()
    {
        Api.Gui.OpenedGuis.OfType<GuiDialogSurvivalHandbook>().FirstOrDefault()?.ReloadPage();
    }

    internal void Open(string page)
    {
        if (Api.LinkProtocols.TryGetValue("handbook", out var open))
            open(new LinkTextComponent("handbook://" + page));
    }

    public void Dispose()
    {
        Api.Event.BlockTexturesLoaded -= RegisterCourses;
        Api.Event.HotkeysChanged -= BindingsChanged;
        Api.Event.ChatMessage -= ChatMessage;
        Api.Event.KeyDown -= OnKey;
        Api.Event.MouseDown -= OnMouse;
        Api.Event.OnTestBlockAccess -= TestAccess;
        Api.Event.UnregisterGameTickListener(listener);
        handbook.OnInitCustomPages -= book.AddPages;
        tutorialProtection.Dispose();
        textLayout.Dispose();
    }
}
