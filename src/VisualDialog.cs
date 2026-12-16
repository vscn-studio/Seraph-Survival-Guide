using Vintagestory.API.Common;
using Vintagestory.API.Client;
using Vintagestory.API.Config;
using Vintagestory.GameContent;

namespace SeraphSurvivalGuide;

internal sealed class VisualDialog(ICoreClientAPI api) : GuiDialog(api)
{
    private Workshop[] list;
    private int selected, step;
    private string cue;
    private float time, yaw, pitch, zoom;
    private bool close, playing, dragging, rebuild, scrubbing;
    private int lastX, lastY;
    private (int Width, int Height, double Scale) layout;
    private ElementBounds viewport;
    private readonly WorkshopScene scene = new(api);
    private GuiDialog previous;
    private Workshop Lesson => list[selected];
    private string T(string key) => Lang.Get("seraphguide:" + key);
    public override string ToggleKeyCombinationCode => null;
    public override bool DisableMouseGrab => true;
    public override bool CaptureAllInputs() => Focused;
    public override double DrawOrder => .85;
    public override double InputOrder => .1;

    private ItemStack example;
    internal void Show(Workshop[] options, ItemStack pageStack = null)
    {
        example = pageStack;
        previous = capi.Gui.OpenedGuis.OfType<GuiDialogSurvivalHandbook>().FirstOrDefault();
        list = options;
        selected = 0;
        playing = true;
        Change(0);
        TryOpen();
    }

    private bool Change(int index)
    {
        step = Math.Clamp(index, 0, Lesson.Steps.Length - 1);
        time = 0;
        scene.Load(Lesson.Steps[step],example);
        Reset();
        rebuild = true;
        return true;
    }

    private bool Reset()
    {
        yaw = close && (scene.Grid || scene.Forming) ? 0 : -.38f;
        pitch = !close ? .28f : scene.Grid ? 1.48f : scene.Forming ? 1.06f : .32f;
        zoom = 1;
        return true;
    }

    private bool TogglePlayback()
    {
        if (time >= 1) Change(step + 1 < Lesson.Steps.Length ? step + 1 : 0);
        playing = !playing;
        rebuild = true;
        return true;
    }

    internal void RefreshBindings() => rebuild = true;

    private void Compose()
    {
        Composers.ClearComposers();
        rebuild = false;
        double width = Math.Clamp(capi.Render.FrameWidth / RuntimeEnv.GUIScale - 80, 480, 840);
        cue = scene.Cue(time);
        var text = Lang.Get(Lesson.Steps[step].Text);
        if (scene.Grid && !scene.Rkn) text = T("vanilla-grid");
        else if (scene.Grid && Lesson.Steps[step].Text != "seraphguide:recipe" && step == 0) text += " " + T("recipe");
        if (scene.MultipleTools) text += " " + T("multi-tool");
        if (scene.Materials?.Length is > 0) text += "<br>" + System.Net.WebUtility.HtmlEncode(scene.Materials);
        if (scene.Missing) text += "<br>" + T("missing");
        // Allow translated bindings, material counts and extra tool passes to wrap
        // before placing the playback row. Shrink the viewport on short screens.
        var measure = ElementBounds.Fixed(0, 0, width - 2, 62).WithEmptyParent();
        measure.CalcWorldBounds();
        var font = CairoFont.WhiteSmallText().WithFontSize(16);
        using var rich = new GuiElementRichtext(capi, VtmlUtil.Richtextify(capi, text, font), measure);
        rich.CalcHeightAndPositions();
        double extra = Math.Max(0, Math.Ceiling(rich.TotalHeight / RuntimeEnv.GUIScale) - 62);
        double height = Math.Clamp(capi.Render.FrameHeight / RuntimeEnv.GUIScale - 326 - extra, 100, 458);
        var bg = ElementBounds.Fixed(0, 0, width + 40, height + 296 + extra);
        var outer = bg.ForkBoundingParent().WithAlignment(EnumDialogArea.CenterMiddle);
        viewport = ElementBounds.Fixed(23, 89, width - 6, height - 6);
        int margin = scene.Forming || scene.Grid ? 52 : 0;
        var composer = capi.Gui.CreateCompo("seraphguide-workshop", outer)
            .AddShadedDialogBG(bg)
            .AddDialogTitleBar(T("visual"), () => TryClose())
            .BeginChildElements(bg)
            .AddInset(ElementBounds.Fixed(20, 86, width, height))
            .AddCustomRender(viewport, DrawScene)
            .AddDropDown(list.Select((_, i) => i.ToString()).ToArray(),
                list.Select(w => w.Title.StartsWith("seraphguide") ? Lang.Get(w.Title) : w.Title).ToArray(), selected,
                (value, on) => { if (on) { selected = int.Parse(value); Change(0); } },
                ElementBounds.Fixed(20, 42, width - 294, 32), "lesson")
            .AddStaticText($"{step + 1} / {Lesson.Steps.Length}", CairoFont.WhiteDetailText(), EnumTextOrientation.Center,
                ElementBounds.Fixed(width - 272, 49, 76, 24))
            .AddSmallButton(T(close ? "stage" : "detail"), () =>
            {
                close = !close;
                rebuild = true;
                return Reset();
            }, ElementBounds.Fixed(width - 190, 42, 68, 22).WithFixedPadding(8, 5), key: "view")
            .AddSmallButton(T("reset"), Reset, ElementBounds.Fixed(width - 96, 42, 100, 22).WithFixedPadding(8, 5), key: "reset")
            .AddIf(width >= 770).AddStaticText(T("orbit"), CairoFont.WhiteDetailText(), EnumTextOrientation.Right,
                ElementBounds.Fixed(20, height + 245 + extra, width, 26)).EndIf()
            .AddSlider(value => { time = value / 100f; playing = false; scrubbing = true; return true; },
                ElementBounds.Fixed(21 + margin, height + 104, width - 2 - 2 * margin, 20), "position")
            .AddDynamicText(cue, CairoFont.WhiteSmallText().WithFontSize(15), 
                ElementBounds.Fixed(21, height + 135, width - 2, 34), "cue")
            .AddRichtext(text, CairoFont.WhiteSmallText().WithFontSize(16),
                ElementBounds.Fixed(21, height + 170, width - 2, 62 + extra), "instructions");
        bool compact = width < 600;
        double buttonWidth = compact ? (width - 20) / 3 : 110;
        ElementBounds Button(int column) => ElementBounds.Fixed(20 + column * (buttonWidth + 10),
            height + 239 + extra, buttonWidth - 16, 22).WithFixedPadding(8, 5);
        if (scene.Forming || scene.Grid)
        {
            bool Seek(int direction)
            {
                time = scene.Seek(time, direction);
                playing = false;
                rebuild = true;
                return true;
            }
            composer.AddSmallButton("−", () => Seek(-1), ElementBounds.Fixed(20, height + 98, 24, 22).WithFixedPadding(8, 5), key: "backAction")
                .AddSmallButton("+", () => Seek(1), ElementBounds.Fixed(width - 20, height + 98, 24, 22).WithFixedPadding(8, 5), key: "nextAction");
        }
        composer.AddSmallButton(T("prev"), () => Change(step - 1), Button(0), key: "prev")
            .AddSmallButton(T(time >= 1 && step + 1 == Lesson.Steps.Length ? "again" : playing ? "pause" : "play"), TogglePlayback, Button(1), key: "play")
            .AddSmallButton(T("forward"), () => Change(step + 1), Button(2), key: "next")
            .EndChildElements().Compose();
        composer.GetButton("prev").Enabled = step > 0;
        composer.GetButton("next").Enabled = step + 1 < Lesson.Steps.Length;
        composer.GetSlider("position").SetValues((int)(time * 100), 0, 100, 1, "%");
        SingleComposer = composer;
    }

    public override void OnRenderGUI(float dt)
    {
        var size = (capi.Render.FrameWidth, capi.Render.FrameHeight, (double)RuntimeEnv.GUIScale);
        if (size != layout) { layout = size; rebuild = true; }
        if (playing && Focused && !dragging && SingleComposer?.GetDropDown("lesson").listMenu.IsOpened != true)
        {
            time = Math.Min(1, time + dt / scene.Duration);
            if (time >= 1)
            {
                if (step + 1 < Lesson.Steps.Length) Change(step + 1);
                else { playing = false; rebuild = true; }
            }
        }
        if (rebuild) Compose();
        string nextCue = scene.Cue(time);
        if (nextCue != cue) SingleComposer.GetDynamicText("cue").SetNewText(cue = nextCue);
        var slider = SingleComposer.GetSlider("position");
        // SetValue alone stretches the old fill texture and leaves the old tooltip in 1.22.
        if (playing && slider.GetValue() != (int)(100 * time))
            slider.SetValues((int)(100 * time), 0, 100, 1, "%");
        base.OnRenderGUI(dt);
    }

    private void DrawScene(float dt, ElementBounds area)
    {
        if (!scene.Failed && !scene.Draw(area, time, yaw, pitch, zoom, close)) rebuild = true;
    }

    public override void OnMouseDown(MouseEvent e)
    {
        if (e.Handled || viewport?.PointInside(e.X, e.Y) != true || SingleComposer.GetDropDown("lesson").listMenu.IsOpened)
        {
            base.OnMouseDown(e);
            return;
        }
        lastX = e.X;
        lastY = e.Y;
        dragging = e.Handled = true;
    }

    public override void OnMouseMove(MouseEvent e)
    {
        if (!dragging) { base.OnMouseMove(e); return; }
        yaw += (e.X - lastX) * .012f;
        pitch = Math.Clamp(pitch + (e.Y - lastY) * .012f, -1.52f, 1.55f);
        lastX = e.X;
        lastY = e.Y;
        e.Handled = true;
    }

    public override void OnMouseUp(MouseEvent e)
    {
        dragging = false;
        base.OnMouseUp(e);
        if (scrubbing) { scrubbing = false; rebuild = true; }
    }

    public override void OnMouseWheel(MouseWheelEventArgs e)
    {
        if (e.IsHandled || viewport?.PointInside(capi.Input.MouseX, capi.Input.MouseY) != true || SingleComposer.GetDropDown("lesson").listMenu.IsOpened)
        {
            base.OnMouseWheel(e);
            if (scrubbing) { scrubbing = false; rebuild = true; }
            return;
        }
        zoom = Math.Clamp(zoom * MathF.Pow(1.13f, e.deltaPrecise), .45f, 3);
        e.SetHandled(true);
    }

    public override void OnGuiClosed()
    {
        dragging = scrubbing = false;
        Composers.ClearComposers();
        scene.Dispose();
        if (previous?.IsOpened() == true) capi.Gui.RequestFocus(previous);
        previous = null;
        example = null;
        base.OnGuiClosed();
    }

    public override void Dispose()
    {
        scene.Dispose();
        base.Dispose();
    }
}



