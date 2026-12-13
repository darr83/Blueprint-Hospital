using BlueprintHospital.Simulation.Core;
using BlueprintHospital.Simulation.Data.Models;

namespace BlueprintHospital.Simulation.Simulation;

/// <summary>How much the number of patients swings from day to day.</summary>
public enum DemandSwings
{
    /// <summary>As the game always was: the calendar nudges the day by a few percent.</summary>
    Steady,

    /// <summary>About 0.75 to 1.4 times an ordinary day.</summary>
    Realistic,

    /// <summary>About half to double an ordinary day.</summary>
    Big,

    /// <summary>About a third to three times an ordinary day.</summary>
    Wild,

    /// <summary>A Career game: the swings grow with the level (gentle on the first levels, big from level 8).</summary>
    ByLevel,
}

/// <summary>
/// The numbers behind a swing setting. <see cref="Amplify"/> stretches the calendar's effect (month, flu, weather,
/// events and shocks) by raising it to this power, so a 7% busier July becomes 18% busier at 2.5. <see cref="MoodSpread"/>
/// is how far the hidden day-to-day mood wanders (busy and quiet spells), and the day never goes outside
/// <see cref="Floor"/> to <see cref="Ceiling"/> times an ordinary day.
/// </summary>
public sealed record SwingSettings(string Name, double Amplify, double MoodSpread, double Floor, double Ceiling, bool Epidemics, bool Shocks)
{
    public static readonly SwingSettings Steady = new("Steady", 1, 0, 0.2, 5, false, false);

    /// <summary>The first Career levels: a little wobble, no outbreaks or storms yet.</summary>
    public static readonly SwingSettings Gentle = new("Gentle", 1, 0.05, 0.75, 1.25, false, false);

    public static readonly SwingSettings Realistic = new("Realistic", 1.5, 0.07, 0.75, 1.4, true, true);

    public static readonly SwingSettings Big = new("Big", 2.5, 0.12, 0.5, 2, true, true);

    public static readonly SwingSettings Wild = new("Wild", 3.5, 0.18, 0.35, 3, true, true);

    public static SwingSettings For(DemandSwings swings) => swings switch
    {
        DemandSwings.Realistic => Realistic,
        DemandSwings.Big => Big,
        DemandSwings.Wild => Wild,
        _ => Steady,
    };

    public static SwingSettings ForLevel(string swings) => swings switch
    {
        "realistic" => Realistic,
        "big" => Big,
        _ => Gentle,
    };
}

/// <summary>
/// How many patients come in today: the level's (or Sandbox's) ordinary day, times a "pressure" number made from
/// the time of year, flu and other outbreaks, the weather, calendar events, shocks from outside and a hidden mood
/// that drifts from day to day, so there are runs of busy days and quiet ones. Everything comes from the game's
/// seed and the date, so the same game always has the same days and nothing extra needs saving.
/// </summary>
public sealed partial class HospitalSimulation
{
    /// <summary>How much of yesterday's mood carries into today (the rest is new). Gives spells of three or four days.</summary>
    public const double MoodCarry = 0.8;

    /// <summary>How many days back the mood remembers (0.8^20 is about 1%).</summary>
    private const int MoodMemory = 20;

    /// <summary>The swing setting this game was started with.</summary>
    public DemandSwings SwingChoice { get; private set; }

    /// <summary>Sandbox: whether outbreaks beyond the yearly winter bugs can come.</summary>
    public bool EpidemicsChoice { get; private set; } = true;

    /// <summary>The swings in force now (a Career game's grow with its level).</summary>
    public SwingSettings Swings
    {
        get
        {
            if (IsTutorial)
            {
                return SwingSettings.Steady;
            }

            if (SwingChoice == DemandSwings.ByLevel)
            {
                var swings = IsCareer && Level >= 1
                    ? Database.Levels.Take(Math.Min(Level, Database.Levels.Count)).Select(l => l.Swings).LastOrDefault(s => s.Length > 0) ?? string.Empty
                    : "big";
                return SwingSettings.ForLevel(swings);
            }

            return SwingSettings.For(SwingChoice);
        }
    }

    /// <summary>Outbreaks beyond the yearly winter bugs are coming in this game, at this level.</summary>
    public bool EpidemicsActive => SeasonsActive && Swings.Epidemics && IsFeatureOn(LevelFeatures.Epidemics) && (IsCareer || EpidemicsChoice);

    /// <summary>Extreme weather and shocks from outside are coming in this game, at this level.</summary>
    public bool ShocksActive => SeasonsActive && Swings.Shocks && IsFeatureOn(LevelFeatures.Shocks);

    /// <summary>While the forecast is being worked out: the time it is made, so it leaves out surprises not yet known about.</summary>
    private DateTime? _forecastFrom;

    /// <summary>Whether a storm or shock is known about at a time: it has started, or is within its warning days.</summary>
    public static bool Announced(EventDay day, DateTime at) =>
        !day.Event.IsSurprise || day.Start <= at || (day.Event.WarningDays > 0 && (day.RunStart - at.Date).TotalDays <= day.Event.WarningDays);

    /// <summary>Works something out as the forecast would know it now: no surprises that haven't been announced.</summary>
    private T AsForecast<T>(Func<T> work)
    {
        var old = _forecastFrom;
        _forecastFrom = Now;
        try
        {
            return work();
        }
        finally
        {
            _forecastFrom = old;
        }
    }

    private void SetUpSwings(DemandSwings swings, bool epidemics)
    {
        SwingChoice = swings;
        EpidemicsChoice = epidemics;
        ApplySwingFilters();
    }

    /// <summary>Lets the season and event calendars know which outbreaks, storms and shocks count (they ask each time, so level-ups take effect at once).</summary>
    private void ApplySwingFilters()
    {
        if (_seasonCalendar is not null)
        {
            _seasonCalendar.Includes = w => !w.IsEpidemic || EpidemicsActive;
        }

        if (_eventCalendar is not null)
        {
            _eventCalendar.Includes = d => !d.Event.IsSurprise || d.Forced || (ShocksActive && (_forecastFrom is not { } from || Announced(d, from)));
        }
    }

    /// <summary>
    /// How busy A&amp;E is at a moment compared with an ordinary day at this level (1): the calendar's effects stretched by
    /// the swing setting, times the day's mood, kept between the setting's floor and ceiling. The weekday and the
    /// time of day come on top, from the arrivals profile.
    /// </summary>
    public double DemandMultiplier(DateTime time) => ClampDemand(Stretch(SeasonalVolume(time)) * Math.Exp(Mood(time)));

    /// <summary>The calendar's effect on a day, stretched by the swing setting.</summary>
    private double Stretch(double volume) => Math.Pow(Math.Max(0.01, volume), Swings.Amplify);

    private double ClampDemand(double value) => Math.Clamp(value, Swings.Floor, Swings.Ceiling);

    /// <summary>
    /// The hidden mood of a moment, as a log of how much busier than usual (0 = usual). Each day has a new nudge
    /// and keeps most of the day before's, so busy and quiet spells come and go. Blended across the day so it
    /// never jumps at midnight.
    /// </summary>
    public double Mood(DateTime time)
    {
        if (Swings.MoodSpread <= 0)
        {
            return 0;
        }

        var day = DayNumber(time);
        var t = time.TimeOfDay.TotalHours / 24;
        return (DayMood(day) * (1 - t)) + (DayMood(day + 1) * t);
    }

    private readonly Dictionary<long, double> _dayMoods = new();

    /// <summary>A day's mood (at its start), from the nudges of the days before it.</summary>
    private double DayMood(long day)
    {
        if (!_dayMoods.TryGetValue(day, out var raw))
        {
            double weight = 1;
            for (var k = 0; k < MoodMemory; k++)
            {
                raw += weight * MoodNudge(day - k);
                weight *= MoodCarry;
            }

            if (_dayMoods.Count > 400)
            {
                _dayMoods.Clear();
            }

            _dayMoods[day] = raw;
        }

        // Each nudge is scaled so the mood's spread settles at MoodSpread.
        return raw * Swings.MoodSpread * Math.Sqrt(1 - (MoodCarry * MoodCarry));
    }

    /// <summary>What the forecast can say about a day's mood: its likeliest value and how unsure it is (both as logs).</summary>
    private (double Centre, double Spread) MoodForecast(DateTime date)
    {
        if (Swings.MoodSpread <= 0)
        {
            return (0, 0);
        }

        var ahead = Math.Max(0, (date.Date - Now.Date).TotalDays);
        if (ahead < 1)
        {
            return (Mood(date), 0);
        }

        // Today's mood fades by MoodCarry a day; the unknown nudges since add up.
        var carry = Math.Pow(MoodCarry, ahead);
        var spread = Swings.MoodSpread * Math.Sqrt(1 - (carry * carry));
        return (Mood(Now) * carry, spread);
    }

    private long DayNumber(DateTime time) => (long)(time.Date - DateTime.MinValue).TotalDays;

    /// <summary>A standard normal number for a day, from the seed.</summary>
    private double MoodNudge(long day)
    {
        var random = new GameRandom(unchecked((int)((SeasonSeed * 2_654_435_761L) ^ (day * 40_503L) ^ 0x5bd1e995)));
        var u = Math.Max(1e-9, random.NextDouble());
        var v = random.NextDouble();
        return Math.Sqrt(-2 * Math.Log(u)) * Math.Cos(2 * Math.PI * v);
    }

    /// <summary>Extra ambulances now (the hospital next door on divert), as a share of the usual arrivals.</summary>
    public double ExtraAmbulancesAt(DateTime time) =>
        CalendarEventsActive ? _eventCalendar!.ActiveAt(time).Sum(d => d.Event.Ambulances) : 0;

    /// <summary>About how many A&amp;E patients an ordinary day brings at this level (or this Sandbox's setting), before swings.</summary>
    public double OrdinaryDayPatients =>
        _arrivalProfile is null ? 0 : _arrivalProfile.HourlyArrivals.Sum() * _options.ArrivalRateMultiplier * PatientVolume * LevelArrivalRate;

    /// <summary>What is making today busier or quieter than an ordinary day, biggest first, in a few words each.</summary>
    public IReadOnlyList<string> DemandReasons()
    {
        var reasons = new List<(double Size, string Text)>();
        var mood = Math.Exp(Mood(Now));
        if (Math.Abs(mood - 1) >= 0.05)
        {
            reasons.Add((Math.Abs(Math.Log(mood)), mood > 1 ? $"a busy spell (+{(mood - 1) * 100:0}%)" : $"a quiet spell ({(mood - 1) * 100:0}%)"));
        }

        if (SeasonsActive)
        {
            var month = Stretch(_seasonCalendar!.Volume(Now));
            if (Math.Abs(month - 1) >= 0.05)
            {
                reasons.Add((Math.Abs(Math.Log(month)), $"the time of year and what's going round ({(month - 1) * 100:+0;-0}%)"));
            }

            foreach (var effect in WeatherEffectsOn(Now).Where(e => Math.Abs(e.Volume - 1) >= 0.02))
            {
                var v = Stretch(effect.Volume);
                reasons.Add((Math.Abs(Math.Log(v)), $"the weather ({(v - 1) * 100:+0;-0}%)"));
            }
        }

        if (CalendarEventsActive)
        {
            foreach (var day in _eventCalendar!.ActiveAt(Now).Where(d => Math.Abs(d.Event.Volume - 1) >= 0.02 || d.Event.Ambulances > 0))
            {
                var v = Stretch(day.Event.Volume);
                var text = day.Event.Ambulances > 0 ? $"{NameOf(day) ?? day.Event.Name} (+{day.Event.Ambulances * 100:0}% ambulances)" : $"{NameOf(day) ?? day.Event.Name} ({(v - 1) * 100:+0;-0}%)";
                reasons.Add((Math.Abs(Math.Log(v)) + day.Event.Ambulances, text));
            }
        }

        return reasons.OrderByDescending(r => r.Size).Select(r => r.Text).ToList();
    }

    /// <summary>The events coming up as the player can know them: calendar days, and storms and shocks once announced.</summary>
    public IReadOnlyList<EventDay> KnownUpcomingEvents(int days) =>
        _eventCalendar is null || !CalendarEventsActive ? Array.Empty<EventDay>() : AsForecast(() => (IReadOnlyList<EventDay>)_eventCalendar.Upcoming(Now, days).ToList());

    /// <summary>The "swings" cheat: how much patient numbers swing (steady, realistic, big, wild, or level for a Career game's).</summary>
    private CheatResult SwingsCheat(string kind)
    {
        DemandSwings? swings = kind switch
        {
            "steady" => DemandSwings.Steady,
            "realistic" => DemandSwings.Realistic,
            "big" => DemandSwings.Big,
            "wild" => DemandSwings.Wild,
            "level" => DemandSwings.ByLevel,
            _ => null,
        };
        if (swings is not { } chosen)
        {
            return new CheatResult(false, $"Usage: swings <steady, realistic, big, wild or level>. Now: {Swings.Name}, {DemandMultiplier(Now):0.00}× an ordinary day.");
        }

        SetUpSwings(chosen, EpidemicsChoice);
        return new CheatResult(true, $"Swings are now {Swings.Name}: right now {DemandMultiplier(Now):0.00}× an ordinary day.");
    }

    /// <summary>The "shock" cheat: a storm, a heatwave or a shock from outside starts now.</summary>
    private CheatResult ShockCheat(string id)
    {
        var surprises = Database.CalendarEvents.Values.Where(e => e.IsSurprise).OrderBy(e => e.Id, StringComparer.Ordinal).ToList();
        if (_eventCalendar is null)
        {
            return new CheatResult(false, "This game has no seasons, so no storms or shocks.");
        }

        if (surprises.FirstOrDefault(e => e.Id == id) is not { } shock)
        {
            return new CheatResult(false, $"Usage: shock <kind>. Kinds: {string.Join(", ", surprises.Select(e => e.Id))}.");
        }

        _eventCalendar.Force(shock, Now.Date);
        return new CheatResult(true, $"{shock.Name} from today ({shock.Days} day{(shock.Days == 1 ? "" : "s")}).");
    }

    /// <summary>The words for a pressure number, for the top bar and the forecast.</summary>
    public static string DemandWord(double demand) => demand switch
    {
        >= 1.6 => "Very busy",
        >= 1.2 => "Busy",
        > 0.85 => "Normal",
        > 0.65 => "Quiet",
        _ => "Very quiet",
    };
}
