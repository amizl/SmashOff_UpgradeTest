using System;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
public enum TerrainType
{
    [Description("Normal")]
    Normal,
    [Description("Defense Bonus")]
    DefenseBonus,
    [Description("Attack Bonus")]
    AttackBonus,
    [Description("Resource Generation")]
    ResourceGen,
    [Description("Healing")]
    Healing
}
public static class EnumExtensions
{
    public static string ToReadableString(this Enum value)
    {
        var field = value.GetType().GetField(value.ToString());
        var attribute = field?.GetCustomAttribute<DescriptionAttribute>();
        return attribute?.Description ?? value.ToString();
    }
}