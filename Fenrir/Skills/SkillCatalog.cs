using Fenrir.Core.Configuration;

namespace Fenrir.Core.Skills;

/// <summary>
/// Единая точка сборки стандартного набора навыков.
/// </summary>
public static class SkillCatalog
{
    public static IReadOnlyList<ISkill> CreateDefault(FenrirConfig? config = null) => new ISkill[]
    {
        new TimeSkill(),
        new SystemSkill(config?.System),
        new CalculatorSkill(),
        new BrowserSkill(),
        new CleanupSkill(),
        new AmdCacheSkill(),
        new DeepCleanSkill()
    };
}
