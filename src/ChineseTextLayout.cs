using Vintagestory.API.Client;
using Vintagestory.API.Config;

namespace SeraphSurvivalGuide;

internal sealed class ChineseTextLayout : IDisposable
{
    private static readonly string[] Locales = ["zh-cn", "zh-tw"];
    private readonly Dictionary<TranslationService, EnumLinebreakBehavior> originals = [];

    internal void Apply()
    {
        foreach (string locale in Locales)
        {
            if (!Lang.AvailableLanguages.TryGetValue(locale, out var service) || service is not TranslationService language ||
                language.LineBreakBehavior is not (EnumLinebreakBehavior.AfterWord or EnumLinebreakBehavior.Default)) continue;
            originals.TryAdd(language, language.LineBreakBehavior);
            language.LineBreakBehavior = EnumLinebreakBehavior.AfterCharacter;
        }
    }

    public void Dispose()
    {
        foreach (var (language, behavior) in originals)
            if (language.LineBreakBehavior == EnumLinebreakBehavior.AfterCharacter)
                language.LineBreakBehavior = behavior;
        originals.Clear();
    }
}
