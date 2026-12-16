using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.GameContent;

namespace SeraphSurvivalGuide;

internal sealed record Chapter(string Id, string[] Mods, string[] Pages, string[] Recipes);

internal sealed class GuideBook(GuideClient client)
{
    internal static bool IsRelevant(Chapter chapter, System.Func<string, bool> hasMod) =>
        chapter.Id is "quickstart" or "controls" or "tools" or "craft" or "fire" or "help" ||
        chapter.Mods.Any(hasMod);

    internal static string ForStep(string id) => "seraph-" + (id switch
    {
        "move" or "cursor" or "inventory" => "controls",
        "stone" or "sticks" or "blade" or "pairknife" or "knife" or "axehead" or "pairaxe" or "axe"
            or "vanilla-knife" or "vanilla-axe" => "tools",
        "reeds" or "surface" or "basket" or "vanilla-reeds" or "vanilla-basket" => "craft",
        "trunk" or "place" or "logs" or "wood" => "logging",
        "vanilla-logs" or "vanilla-wood" => "quickstart",
        "vanilla-starter" or "vanilla-torch" => "fire",
        "drink" => "water",
        "food" => "food",
        "care" => "care",
        "shelter" => "climate",
        "community" => "village",
        "next" or "finish" => "quickstart",
        _ => "fire"
    });

    internal void AddPages(List<GuiHandbookPage> pages)
    {
        var chapters = client.Api.Assets.Get(client.Domain + ":config/chapters.json").ToObject<Chapter[]>()
            .Where(chapter => IsRelevant(chapter, client.HasMod)).ToArray();
        client.Visuals.Load(chapters);
        var byCode = pages.OfType<GuiHandbookTextPage>().GroupBy(p => p.PageCode)
            .ToDictionary(g => g.Key, g => g.First().Title);
        foreach (var chapter in chapters)
        {
            var page = new GuidePage(client, chapter, chapters, byCode);
            page.Init(client.Api);
            pages.Add(page);
        }
    }
}

internal sealed class GuidePage : GuiHandbookTextPage
{
    private readonly GuideClient client;
    private readonly Chapter current;
    private readonly Chapter[] chapters;
    private readonly Dictionary<string, string> links;
    private readonly string modules;

    internal GuidePage(GuideClient client, Chapter current, Chapter[] chapters, Dictionary<string, string> links)
    {
        this.client = client;
        this.current = current;
        this.chapters = chapters;
        this.links = links;
        pageCode = "seraph-" + current.Id;
        categoryCode = "guide";
        Title = client.Domain + ":chapter-" + current.Id;
        Text = client.Domain + ":body-" + current.Id;
        modules = string.Join(" · ", current.Mods.Select(id => client.Api.ModLoader.GetMod(id)?.Info.Name)
            .Where(s => !string.IsNullOrEmpty(s)));
    }

    public override PageText GetPageText()
    {
        var result = base.GetPageText();
        result.Text += " " + modules + " " + string.Join(" ", current.Mods);
        return result;
    }

    public override void ComposePage(GuiComposer composer, ElementBounds bounds, ItemStack[] stacks, ActionConsumable<string> open)
    {
        var content = new GuideContent(client);
        if (current.Id == "quickstart") content.Controls();
        else
        {
            content.Button("menu", () => client.Open("seraph-quickstart"));
            content.Line();
        }
        string body = BodyText();
        content.Text("<strong>" + client.T("chapter-" + current.Id) + "</strong><br>" + body);
        content.Line();
        if (current.Id == "quickstart")
        {
            foreach (var chapter in chapters.Skip(1))
            {
                content.Button("chapter-" + chapter.Id, () => client.Open("seraph-" + chapter.Id));
                content.Line();
            }
        }
        if (current.Id == "tools" && client.HasMod("toolsmith"))
        {
            content.Assembly(false);
            content.Line();
            content.Assembly(true);
            content.Line();
        }
        foreach (var output in current.Recipes)
        {
            content.Recipe(output);
            content.Line();
        }
        var references = current.Pages.Where(links.ContainsKey).ToArray();
        if (references.Length > 0)
        {
            content.Text("<br><strong>" + client.T("more") + "</strong>");
            foreach (var code in references)
                content.Text($"<br>• <a href=\"handbook://{code}\">{Vintagestory.API.Config.Lang.Get(links[code])}</a>");
            content.Line();
        }
        if (modules.Length > 0) content.Text("<br>" + client.T("included") + "　" +
            modules.Replace("&", "＆").Replace("<", "〈").Replace(">", "〉"));
        content.Line();
        int next = Array.IndexOf(chapters, current) + 1;
        if (next < chapters.Length && current.Id != "quickstart")
            content.Button("chapter-" + chapters[next].Id, () => client.Open("seraph-" + chapters[next].Id));
        composer.AddRichtext(content.Parts.ToArray(), bounds, "richtext");
    }

    private string BodyText()
    {
        if (client.Domain == "seraphguide") return Text;
        string fallback = current.Id switch
        {
            "tools" when !client.HasMod("toolsmith") => "body-tools-vanilla",
            "craft" when !client.HasMod("rkncrafting") => "body-craft-vanilla",
            "water" when !client.HasMod("vsslssmod") => "body-water-vanilla",
            "fire" when !client.HasMod("vsslssmod") => "body-fire-vanilla",
            "climate" when !client.HasMod("vsslssmod") => "body-climate-vanilla",
            "care" when !client.HasMod("vsslssmod") => "body-care-vanilla",
            "clean" when !client.HasMod("vsslssmod") => "body-clean-vanilla",
            "village" when !client.HasMod("vsscsmod") => "body-village-vanilla",
            _ => null
        };
        return fallback == null ? Text : client.T(fallback);
    }
}

