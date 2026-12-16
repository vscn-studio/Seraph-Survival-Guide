using Vintagestory.API.Client;
using Vintagestory.API.Config;
using SeraphSurvivalGuide;
using Vintagestory.API.Common;

internal static class LayoutChecks
{
    public static void Run(ICoreClientAPI api, ItemStack reeds, ItemStack basket, Action<int, int> setMouse)
    {
        Lang.ChangeLanguage("zh-cn");
        var chinese = new TranslationService("zh-cn", null);
        Lang.AvailableLanguages["zh-cn"] = chinese;
        RuntimeEnv.GUIScale = 1;
        if (!HasOverflow(api, "按 <hk>jump</hk> 后继续向前移动，确认鼠标释放后点击教程链接。", 100))
            throw new Exception("expected the original Chinese word wrapping to reproduce overflow");
        using var layout = new ChineseTextLayout();
        layout.Apply();
        foreach (float scale in new[] { 0.75f, 1, 1.5f, 2, 3 })
        {
            RuntimeEnv.GUIScale = scale;
            var font = CairoFont.WhiteSmallText().WithFont("Microsoft YaHei").WithFontSize(16);
            var parts = new List<RichTextComponentBase>();
            parts.AddRange(GuideMarkup.NormalizeBreaks(api, VtmlUtil.Richtextify(api,
                "1. 移动　<hk>walkforward</hk><hk>walkbackward</hk><hk>walkleft</hk><hk>walkright</hk><br>" +
                "跳跃　<hk>jump</hk>　潜行　<hk>sneak</hk><br>冲刺　<hk>sprint</hk><br>", font)));
            var clicks = new List<string>();
            foreach (string label in new[] { "跳过本步", "步骤详解", "教程目录" })
                parts.AddRange(GuideMarkup.SpacedLink(api, label, () => clicks.Add(label)));
            if (parts.OfType<HotkeyComponent>().Count() != 7)
                throw new Exception("VTML hotkeys must use native keycaps");
            if (parts.OfType<LinkTextComponent>().Count() != 3)
                throw new Exception("actions must use native link text");
            parts.Add(new ClearFloatTextComponent(api, 4));
            var parent = ElementBounds.Fixed(0, 0, 600, 600).WithEmptyParent();
            parent.CalcWorldBounds();
            var bounds = ElementBounds.Fixed(0, 0, 300, 200).WithParent(parent);
            bounds.CalcWorldBounds();
            using var rich = new GuiElementRichtext(api, parts.ToArray(), bounds);
            rich.CalcHeightAndPositions();
            var links = parts.OfType<LinkTextComponent>().ToArray();
            if (links.Any(link => link.BoundsPerLine.Length == 0)) throw new Exception("link layout");
            var consecutiveKeys = parts.OfType<HotkeyComponent>().Take(4).ToArray();
            for (int i = 1; i < consecutiveKeys.Length; i++)
            {
                var previous = consecutiveKeys[i - 1].BoundsPerLine.Single();
                var current = consecutiveKeys[i].BoundsPerLine.Single();
                if (current.X - (previous.X + previous.Width) < 3 * scale)
                    throw new Exception($"native keycaps need a visible gap at scale {scale}, measured {current.X - (previous.X + previous.Width)}. Previous [{previous.X},{previous.Width}] current [{current.X},{current.Width}]");
            }
            foreach (var link in links)
            {
                var rect = link.BoundsPerLine[^1];
                int x = (int)(rect.X + rect.Width / 2), y = (int)(rect.Y + rect.Height / 2);
                setMouse(x, y);
                var down = new MouseEvent(x, y, EnumMouseButton.Left, 0);
                link.OnMouseDown(down);
                link.OnMouseUp(new MouseEvent(x, y, EnumMouseButton.Left, 0));
            }
            if (!clicks.SequenceEqual(new[] { "跳过本步", "步骤详解", "教程目录" }))
                throw new Exception("native link click routing");
            CheckRecipe(api, reeds, basket, scale);
            CheckBreaks(api, font);
            CheckMixedText(api, "窄界面的中文文本也要正常换行，符号 + 和英文 Shift 不能造成整段越界。", 100);
            foreach (double width in new[] { 280d, 300, 450 })
            {
                CheckMixedText(api, GuideSystem.WelcomeMessage, width);
                CheckMixedText(api, "按 <hk>jump</hk> 后继续向前移动，确认鼠标释放后点击教程链接。" +
                    "Shift + 右键 2.5 秒，然后<a href=\"handbook://seraph-tools\">检查双手放法</a>继续下一步。", width);
            }
            var controls = parts.OfType<RichTextComponent>().Where(part =>
                part is HotkeyComponent || part is LinkTextComponent).ToArray();
            foreach (var control in controls)
            {
                var boxes = control.BoundsPerLine;
                var box = boxes[^1];
                double visibleHeight = box.Height;
                if (boxes.Any(rect => rect.X < 0 || rect.X + rect.Width > 300 * scale + 1))
                    throw new Exception($"width overflow at {scale} for {control.DisplayText}: {string.Join(";", boxes.Select(rect => $"{rect.X}+{rect.Width}"))}");
                foreach (var other in controls)
                {
                    if (ReferenceEquals(control, other)) continue;
                    var otherBox = other.BoundsPerLine[^1];
                    if (box.X < otherBox.X + otherBox.Width && otherBox.X < box.X + box.Width &&
                        box.Y < otherBox.Y + otherBox.Height - 1 && otherBox.Y < box.Y + visibleHeight - 1)
                        throw new Exception($"overlapping native controls at {scale}: {control.DisplayText} [{box.X},{box.Y},{box.Width},{box.Height}] / {other.DisplayText} [{otherBox.X},{otherBox.Y},{otherBox.Width},{otherBox.Height}]");
                }
            }
            using var surface = new Cairo.ImageSurface(Cairo.Format.Argb32, (int)(316 * scale), (int)(rich.TotalHeight + 24 * scale));
            using var context = new Cairo.Context(surface);
            context.SetSourceRGB(.25, .23, .19);
            context.Paint();
            context.Translate(8 * scale, 8 * scale);
            foreach (var part in parts) part.ComposeElements(context, surface);
            if (scale == 2) surface.WriteToPng("obj/controls-preview.png");
        }
        Console.WriteLine("PASS  300-wide HUD, Chinese mixed text, chat links, native keycaps and recipe cells at five GUI scales");
        layout.Dispose();
        if (chinese.LineBreakBehavior != EnumLinebreakBehavior.AfterWord)
            throw new Exception("restore original Chinese wrapping on disposal");
    }

    private static bool HasOverflow(ICoreClientAPI api, string markup, double width)
    {
        var parts = VtmlUtil.Richtextify(api, markup, CairoFont.WhiteSmallText().WithFont("Microsoft YaHei").WithFontSize(16));
        var root = ElementBounds.Fixed(0, 0, 600, 600).WithEmptyParent();
        root.CalcWorldBounds();
        using var rich = new GuiElementRichtext(api, parts, ElementBounds.Fixed(0, 0, width, 200).WithParent(root));
        rich.CalcHeightAndPositions();
        return parts.SelectMany(p => p.BoundsPerLine).Any(b => b.X < 0 || b.X + b.Width > width * RuntimeEnv.GUIScale + 1);
    }

    private static void CheckMixedText(ICoreClientAPI api, string markup, double width)
    {
        if (HasOverflow(api, markup, width))
            throw new Exception($"Chinese mixed text overflows at width {width}, scale {RuntimeEnv.GUIScale}");
        var parts = VtmlUtil.Richtextify(api, markup, CairoFont.WhiteSmallText().WithFont("Microsoft YaHei").WithFontSize(16));
        var root = ElementBounds.Fixed(0, 0, 600, 600).WithEmptyParent();
        root.CalcWorldBounds();
        using var rich = new GuiElementRichtext(api, parts, ElementBounds.Fixed(0, 0, width, 200).WithParent(root));
        rich.CalcHeightAndPositions();
        for (int i = 0; i < parts.Length; i++)
            for (int j = i + 1; j < parts.Length; j++)
                foreach (var a in parts[i].BoundsPerLine.Where(b => b.Width > 0))
                    foreach (var b in parts[j].BoundsPerLine.Where(b => b.Width > 0))
                        if (Math.Abs(a.Y - b.Y) < 1 && a.X < b.X + b.Width - 1 && b.X < a.X + a.Width - 1)
                            throw new Exception("overlapping Chinese text and interactive components");
        if (rich.TotalHeight > rich.Bounds.fixedHeight * RuntimeEnv.GUIScale + 1)
            throw new Exception("rich text height clips content");
    }

    private static void CheckBreaks(ICoreClientAPI api, CairoFont font)
    {
        var parts = GuideMarkup.NormalizeBreaks(api, VtmlUtil.Richtextify(api,
            "第一段<br><br>第二段<br>", font)).ToArray();
        if (parts.OfType<ClearFloatTextComponent>().Count() != 1)
            throw new Exception("consecutive/trailing line breaks should not add blank rows");
        var gap = parts.OfType<ClearFloatTextComponent>().Single();
        if (gap.UnscaledMarginTop != 2) throw new Exception("paragraph break spacing");
        var root = ElementBounds.Fixed(0, 0, 300, 300).WithEmptyParent();
        root.CalcWorldBounds();
        var bounds = ElementBounds.Fixed(0, 0, 300, 260).WithParent(root);
        using var rich = new GuiElementRichtext(api, parts, bounds);
        rich.CalcHeightAndPositions();
        var text = parts.OfType<RichTextComponent>().Where(p => p.DisplayText.Contains("第一段") || p.DisplayText.Contains("第二段")).ToArray();
        if (text.Length != 2 || text[1].BoundsPerLine[0].Y <= text[0].BoundsPerLine[0].Y)
            throw new Exception("paragraph line position");

        var inline = GuideMarkup.NormalizeBreaks(api, VtmlUtil.Richtextify(api,
            "前<a href=\"handbook://tutorial-firststeps\">教程链接</a>后", font)).ToArray();
        var inlineLink = inline.OfType<LinkTextComponent>().Single();
        int linkIndex = Array.IndexOf(inline, inlineLink);
        if (linkIndex == 0 || inline[linkIndex - 1] is not RichTextComponent { DisplayText: "　" })
            throw new Exception("inline links need an explicit spacer in the text flow");
        var inlineRoot = ElementBounds.Fixed(0, 0, 300, 100).WithEmptyParent();
        inlineRoot.CalcWorldBounds();
        using var inlineRich = new GuiElementRichtext(api, inline, ElementBounds.Fixed(0, 0, 280, 80).WithParent(inlineRoot));
        inlineRich.CalcHeightAndPositions();
        if (inline[linkIndex - 1].BoundsPerLine.Single().Width < 8 * RuntimeEnv.GUIScale)
            throw new Exception("ideographic spaces must reserve their advance width");
        var before = inline.OfType<RichTextComponent>().Single(p => p.DisplayText.Contains("前"));
        var after = inline.OfType<RichTextComponent>().Single(p => p.DisplayText.Contains("后"));
        if (inlineLink.BoundsPerLine[0].X < before.BoundsPerLine[^1].X + before.BoundsPerLine[^1].Width ||
            after.BoundsPerLine[0].X < inlineLink.BoundsPerLine[^1].X + inlineLink.BoundsPerLine[^1].Width)
            throw new Exception("inline link overlaps or crowds adjacent text");

    }

    private static void CheckRecipe(ICoreClientAPI api, ItemStack reeds, ItemStack basket, float scale)
    {
        var reed = new CraftingRecipeIngredient { Code = reeds.Collectible.Code, Quantity = 2,
            ResolvedItemStack = reeds, MatchingType = EnumRecipeMatchType.Exact };
        var recipe = new GridRecipe { Width = 3, Height = 2, ResolvedIngredients = [reed, null, reed, reed, reed, reed],
            Output = new CraftingRecipeIngredient { ResolvedItemStack = basket } };
        var selected = new List<ItemStack>();
        var grid = new SlideshowGridRecipeTextComponent(api, [recipe], 38, EnumFloat.Inline, selected.Add);
        for (int x = 0; x < 3; x++)
            for (int y = 0; y < 3; y++)
                grid.OnMouseDown(new MouseEvent((int)((19 + x * 41) * scale), (int)((19 + y * 41) * scale),
                    EnumMouseButton.Left, 0));
        grid.Dispose();
        if (selected.Count != 5 || selected.Any(s => s != reeds || s.StackSize != 2))
            throw new Exception("basket grid");
    }
}
