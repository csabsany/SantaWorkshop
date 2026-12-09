using SantaWorkshop.Shared;
using SantaWorkshop.Simulation;

namespace SantaWorkshop.Web.Components;

public static class Format
{
    public static string Percent(double value) => $"{Math.Round(value * 100)}%";

    public static string Hat(Elf elf) => $"background: hsl({elf.Hue:0}, 75%, 45%)";

    public static string Time(long tick) =>
        Ui.T("memory.time", tick / SimConstants.TicksPerDay, tick % SimConstants.TicksPerDay);

    public static string Time(MemoryEntry entry) => Time((long)(entry.Timestamp - SimConstants.Epoch).TotalHours);

    public static string Emotion(double value) => value switch
    {
        >= 0.3 => "positive",
        <= -0.3 => "negative",
        _ => "neutral"
    };

    public static string Category(EventCategory category) => category switch
    {
        EventCategory.Language => "🗣",
        EventCategory.Birth => "👶",
        EventCategory.Death => "🕯",
        EventCategory.Building => "🏗",
        EventCategory.Society => "🤝",
        EventCategory.Discovery => "🔭",
        EventCategory.Danger => "⚠",
        EventCategory.Player => "🌠",
        _ => "🌍"
    };

    public static string Activity(SimulationEngine engine, Elf elf)
    {
        var target = engine.NameOf(elf.TargetId);
        return elf.Action switch
        {
            ElfAction.Rest => Ui.T(elf.ActionProgress > 0 ? "act.Sleeping" : "act.Rest"),
            ElfAction.Socialize or ElfAction.GiveGift or ElfAction.FollowParent =>
                target is null ? Ui.T($"act.{elf.Action}Alone") : Ui.T($"act.{elf.Action}", target),
            _ => Ui.T($"act.{elf.Action}")
        };
    }
}
