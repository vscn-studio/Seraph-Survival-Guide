using Vintagestory.API.Client;
using Vintagestory.API.Common;

namespace SeraphSurvivalGuide;

internal static class GuideMarkup
{
    internal static LinkTextComponent Link(ICoreClientAPI api, string label, Action action)
    {
        var link = new LinkTextComponent(api, label, CairoFont.WhiteSmallText().WithFontSize(16),
            _ => action());
        link.PaddingRight = 0;
        return link;
    }

    internal static IEnumerable<RichTextComponentBase> SpacedLink(ICoreClientAPI api, string label, Action action)
    {
        yield return new GuideSpace(api, CairoFont.WhiteSmallText().WithFontSize(16));
        yield return Link(api, label, action);
    }

    private static RichTextComponentBase NormalizeComponent(RichTextComponentBase part)
    {
        if (part is HotkeyComponent key)
        {
            // Native keycaps have only a one-pixel right pad. Leave visible room between adjacent keys.
            key.PaddingLeft = Math.Max(key.PaddingLeft, 3);
            key.PaddingRight = Math.Max(key.PaddingRight, 4);
        }
        if (part is LinkTextComponent link)
        {
            // Reserve spacing before links. Right padding is added after native wrapping
            // and can push the link texture beyond the HUD's right edge.
            link.PaddingLeft = 0;
            link.PaddingRight = 0;
        }
        if (part is RichTextComponent text && text.Font != null && text.Font.LineHeightMultiplier > 1.1)
            text.Font = text.Font.Clone().WithLineHeightMultiplier(1.1);
        return part;
    }

    internal static IEnumerable<RichTextComponentBase> NormalizeBreaks(
        ICoreClientAPI api, RichTextComponentBase[] source)
    {
        var pendingBreaks = 0;
        bool hasOutput = false;
        foreach (var part in source)
        {
            if (part is RichTextComponent { DisplayText: "\n" or "\r\n" })
            {
                part.Dispose();
                pendingBreaks++;
                continue;
            }
            if (pendingBreaks > 0)
            {
                if (hasOutput)
                    yield return new ClearFloatTextComponent(api, pendingBreaks > 1 ? 2 : 0);
                pendingBreaks = 0;
            }
            if (part is LinkTextComponent link)
                yield return new GuideSpace(api, link.Font.Clone());
            yield return NormalizeComponent(part);
            hasOutput = true;
        }
    }
}

internal sealed class GuideSpace(ICoreClientAPI api, CairoFont font) : RichTextComponent(api, "　", font)
{
    public override EnumCalcBoundsResult CalcBounds(TextFlowPath[] flowPath, double currentLineHeight,
        double offsetX, double lineY, out double nextOffsetX)
    {
        var result = base.CalcBounds(flowPath, currentLineHeight, offsetX, lineY, out nextOffsetX);
        if (BoundsPerLine.Length == 0) return result;
        var box = BoundsPerLine[^1];
        var path = GetCurrentFlowPathSection(flowPath, box.Y);
        if (path == null) return result;
        // Whitespace has no ink width. Its advance still needs room in the text flow.
        box.Width = Math.Max(0, Math.Min(Font.GetTextExtents(DisplayText).XAdvance, path.X2 - box.X));
        nextOffsetX = box.X + box.Width;
        return result;
    }
}
