namespace CocoPilot;

public enum DayPhase
{
    Morning,    // 06–10: wakes up, washes herself, playful
    Day,        // 10–18: normal
    Evening,    // 18–22: calmer, naps more
    Night,      // 22–06: mostly sleeps, comes by rarely
}

public static class DayTime
{
    public static DayPhase Current(Options options) =>
        options.ForcedPhase ?? FromHour(DateTime.Now.Hour);

    public static DayPhase FromHour(int hour) => hour switch
    {
        >= 6 and < 10 => DayPhase.Morning,
        >= 10 and < 18 => DayPhase.Day,
        >= 18 and < 22 => DayPhase.Evening,
        _ => DayPhase.Night,
    };

    public static bool TryParse(string text, out DayPhase phase)
    {
        switch (text.ToLowerInvariant())
        {
            case "morgen" or "morning":
                phase = DayPhase.Morning;
                return true;
            case "tag" or "day":
                phase = DayPhase.Day;
                return true;
            case "abend" or "evening":
                phase = DayPhase.Evening;
                return true;
            case "nacht" or "night":
                phase = DayPhase.Night;
                return true;
            default:
                phase = default;
                return false;
        }
    }
}
