using Fenrir.Core.Configuration;
using Fenrir.Core.Skills;

namespace Fenrir.Tests;

public sealed class SkillCatalogTests
{
    [Fact]
    public void CreateDefault_ReturnsExpectedSkillsInOrder()
    {
        IReadOnlyList<ISkill> skills = SkillCatalog.CreateDefault();

        Assert.Equal(
            new[]
            {
                "time",
                "system",
                "calculator",
                "browser",
                "cleanup",
                "amd-cache",
                "deep-clean"
            },
            skills.Select(skill => skill.Name));
    }

    [Fact]
    public void CreateDefault_WithConfig_BuildsAllSkills()
    {
        var config = new FenrirConfig
        {
            System = new SystemControlConfig
            {
                ShutdownDelaySeconds = 30,
                VolumeStepPercent = 4
            }
        };

        IReadOnlyList<ISkill> skills = SkillCatalog.CreateDefault(config);

        Assert.Equal(7, skills.Count);
        Assert.Contains(skills, skill => skill.Name == "system");
    }

    [Fact]
    public void CreateDefault_WithoutConfig_UsesDefaults()
    {
        IReadOnlyList<ISkill> skills = SkillCatalog.CreateDefault();

        Assert.All(skills, skill => Assert.False(string.IsNullOrWhiteSpace(skill.Description)));
        Assert.All(skills, skill => Assert.NotEmpty(skill.Triggers));
    }
}
