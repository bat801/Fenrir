namespace Fenrir.Core.Skills;

/// <summary>
/// Единая точка сборки стандартного набора навыков.
/// </summary>
public static class SkillCatalog
{
    public static IReadOnlyList<ISkill> CreateDefault() => new ISkill[]
    {
        new TimeSkill(),
        new SystemSkill(),
        new CalculatorSkill(),
        new BrowserSkill(),
        new CleanupSkill(),
        new AmdCacheSkill(),
        new DeepCleanSkill()
    };
}
