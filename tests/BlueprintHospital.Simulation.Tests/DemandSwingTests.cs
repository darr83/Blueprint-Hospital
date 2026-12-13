using BlueprintHospital.Simulation.Core;
using BlueprintHospital.Simulation.Data.Models;
using BlueprintHospital.Simulation.Patients;
using BlueprintHospital.Simulation.Simulation;
using BlueprintHospital.Simulation.Staff;
using Xunit;

namespace BlueprintHospital.Simulation.Tests;

/// <summary>Massively variable patient numbers: busy and quiet spells, epidemics, extreme weather, shocks and surge actions.</summary>
public class DemandSwingTests
{
    private static readonly DateTime YearStart = new(2027, 1, 1, 0, 0, 0);

    /// <summary>How busy each day of a year is (the day's average pressure).</summary>
    private static List<double> Year(HospitalSimulation sim, int year = 2027)
    {
        var days = new List<double>();
        for (var d = new DateTime(year, 1, 1); d.Year == year; d = d.AddDays(1))
        {
            days.Add(Enumerable.Range(0, 6).Average(h => sim.DemandMultiplier(d.AddHours(2 + (h * 4)))));
        }

        return days;
    }

    [Fact]
    public void Steady_is_the_calendar_as_it_always_was()
    {
        var sim = new SimulationHarness(seed: 5, seasons: true).Sim;
        foreach (var time in new[] { new DateTime(2027, 2, 3, 10, 0, 0), new DateTime(2027, 7, 14, 15, 0, 0), new DateTime(2027, 12, 31, 23, 0, 0) })
        {
            Assert.Equal(sim.SeasonalVolume(time), sim.DemandMultiplier(time), 6);
        }

        Assert.Equal(0, sim.Mood(new DateTime(2027, 3, 3, 12, 0, 0)));
        Assert.False(sim.EpidemicsActive);
        Assert.False(sim.ShocksActive);
    }

    [Fact]
    public void Big_swings_run_from_half_an_ordinary_day_to_double_in_spells()
    {
        var sim = new SimulationHarness(seed: 11, seasons: true, swings: DemandSwings.Big).Sim;
        var days = Year(sim);
        Assert.All(days, d => Assert.InRange(d, 0.5 - 1e-9, 2.0 + 1e-9));
        Assert.True(days.Max() > 1.45, $"busiest day {days.Max():0.00}");
        Assert.True(days.Min() < 0.75, $"quietest day {days.Min():0.00}");

        // Busy and quiet spells: one day's mood is like the day before's.
        var moods = Enumerable.Range(0, 365).Select(i => sim.Mood(YearStart.AddDays(i).AddHours(1))).ToList();
        var mean = moods.Average();
        var lag = Enumerable.Range(1, 364).Sum(i => (moods[i] - mean) * (moods[i - 1] - mean)) / moods.Sum(m => (m - mean) * (m - mean));
        Assert.True(lag > 0.6, $"day-to-day carry {lag:0.00}");

        // The same game always has the same days.
        Assert.Equal(days, Year(new SimulationHarness(seed: 11, seasons: true, swings: DemandSwings.Big).Sim));
        Assert.NotEqual(days, Year(new SimulationHarness(seed: 12, seasons: true, swings: DemandSwings.Big).Sim));
    }

    [Fact]
    public void Each_setting_keeps_to_its_floor_and_ceiling_and_wild_swings_most()
    {
        var realistic = Year(new SimulationHarness(seed: 3, seasons: true, swings: DemandSwings.Realistic).Sim);
        var wild = Year(new SimulationHarness(seed: 3, seasons: true, swings: DemandSwings.Wild).Sim);
        Assert.All(realistic, d => Assert.InRange(d, 0.75 - 1e-9, 1.4 + 1e-9));
        Assert.All(wild, d => Assert.InRange(d, 0.35 - 1e-9, 3.0 + 1e-9));
        Assert.True(wild.Max() / wild.Min() > realistic.Max() / realistic.Min());
    }

    [Fact]
    public void Even_without_seasons_the_mood_still_moves_the_day()
    {
        var sim = new SimulationHarness(seed: 8, swings: DemandSwings.Big).Sim;
        var days = Year(sim);
        Assert.True(days.Max() - days.Min() > 0.3);
    }

    [Fact]
    public void Career_swings_grow_with_the_level_and_epidemics_and_shocks_come_at_level_8()
    {
        var h = new SimulationHarness(seed: 2, seasons: true, type: GameType.Career, swings: DemandSwings.ByLevel);
        var sim = h.Sim;
        sim.SetLevel(1);
        Assert.Equal("Gentle", sim.Swings.Name);
        Assert.All(Year(sim), d => Assert.InRange(d, 0.75 - 1e-9, 1.25 + 1e-9));
        sim.SetLevel(5);
        Assert.Equal("Realistic", sim.Swings.Name);
        Assert.False(sim.EpidemicsActive);
        Assert.False(sim.ShocksActive);
        sim.SetLevel(8);
        Assert.Equal("Big", sim.Swings.Name);
        Assert.True(sim.EpidemicsActive);
        Assert.True(sim.ShocksActive);
    }

    [Fact]
    public void Epidemics_come_some_years_and_not_others_and_can_be_switched_off()
    {
        var sim = new SimulationHarness(seed: 17, seasons: true, swings: DemandSwings.Big).Sim;
        var covid = sim.Database.Conditions["covid19"];
        var peaks = Enumerable.Range(2027, 8).Select(y => Enumerable.Range(0, 365).Max(d => sim.SeasonalWeight(covid, new DateTime(y, 1, 1).AddDays(d)))).ToList();
        Assert.Contains(peaks, p => p > 10);
        Assert.Contains(peaks, p => p < 1.5);

        var off = new SimulationHarness(seed: 17, seasons: true, swings: DemandSwings.Big, epidemics: false).Sim;
        Assert.False(off.EpidemicsActive);
        Assert.All(Enumerable.Range(0, 365 * 3), d => Assert.Equal(1, off.SeasonalWeight(covid, new DateTime(2027, 1, 1).AddDays(d)), 6));
    }

    /// <summary>The first day in the next few years with this event on, in a Big-swing game with this seed.</summary>
    private static (SimulationHarness H, EventDay Day)? Find(string id, int seedFrom = 1)
    {
        for (var seed = seedFrom; seed < seedFrom + 40; seed++)
        {
            var h = new SimulationHarness(seed: seed, seasons: true, swings: DemandSwings.Big);
            if (h.Sim.CalendarEvents!.Upcoming(new DateTime(2027, 1, 10), 3 * 365).FirstOrDefault(d => d.Event.Id == id) is { } day)
            {
                return (h, day);
            }
        }

        return null;
    }

    [Fact]
    public void A_snow_week_takes_over_the_weather_and_brings_broken_hips()
    {
        var (h, day) = Find("beast_from_the_east") ?? throw new Xunit.Sdk.XunitException("no Beast from the East in 40 games");
        var weather = h.Sim.WeatherOn(day.Day.AddDays(1))!;
        Assert.True(weather.SnowLying);
        Assert.Equal("Beast from the East", weather.Named);
        var hip = h.Database.Conditions["fractured_neck_of_femur"];
        Assert.True(h.Sim.SeasonalWeight(hip, day.Day.AddDays(1).AddHours(12)) > 2.5);
    }

    [Fact]
    public void Storms_are_named_and_forecast_but_thunderstorm_asthma_is_a_surprise()
    {
        var (h, storm) = Find("named_storm") ?? throw new Xunit.Sdk.XunitException("no storm");
        h.Clock.RestoreState(new ClockState(storm.RunStart.AddDays(-2).AddHours(9), 0, h.Clock.Speed));
        var outlook = h.Sim.WeekOutlook();
        var name = h.Sim.NameOf(storm)!;
        Assert.StartsWith("Storm ", name);
        Assert.Contains(outlook[2].Notes, n => n == name);
        Assert.Contains(h.Sim.News(), n => n.Contains(name, StringComparison.Ordinal));

        var (a, asthma) = Find("thunderstorm_asthma") ?? throw new Xunit.Sdk.XunitException("no thunderstorm asthma");
        a.Clock.RestoreState(new ClockState(asthma.Day.AddHours(9), 0, h.Clock.Speed));
        Assert.DoesNotContain(a.Sim.WeekOutlook()[0].Notes, n => n == "Thunderstorm asthma");
        Assert.DoesNotContain(a.Sim.News(), n => n.Contains("Thunderstorm asthma", StringComparison.Ordinal));
        a.Clock.RestoreState(new ClockState(asthma.Day.AddHours(19), 0, h.Clock.Speed));
        Assert.Contains(a.Sim.News(), n => n.Contains("Thunderstorm asthma", StringComparison.Ordinal));
        var wheeze = a.Database.Conditions["asthma_exacerbation"];
        Assert.True(a.Sim.SeasonalWeight(wheeze, asthma.Day.AddHours(19)) > 8);
    }

    [Fact]
    public void The_forecast_gives_a_range_that_widens_further_ahead()
    {
        var h = new SimulationHarness(seed: 6, seasons: true, swings: DemandSwings.Big);
        var week = h.Sim.WeekOutlook();
        Assert.Equal(week[0].Low, week[0].High, 6);
        Assert.True(week[6].High - week[6].Low > week[1].High - week[1].Low);
        Assert.All(week, d => Assert.InRange(d.Busyness, d.Low, d.High));
    }

    [Fact]
    public void The_hospital_next_door_on_divert_sends_extra_ambulances()
    {
        var (h, day) = Find("neighbour_divert") ?? throw new Xunit.Sdk.XunitException("no divert");
        Assert.Equal(0.5, h.Sim.ExtraAmbulancesAt(day.Start.AddHours(1)), 6);
        Assert.Equal(0, h.Sim.ExtraAmbulancesAt(day.Start.AddHours(-2)), 6);
    }

    [Fact]
    public void Bank_staff_join_for_the_shift_then_go_home()
    {
        var h = new SimulationHarness(seed: 4);
        h.Sim.RunCheat("money 100000");
        var before = h.Sim.Staff.Count;
        var balance = h.Sim.Balance;
        Assert.True(h.Sim.TakeSurgeAction(SurgeAction.BankStaff));
        Assert.Equal(before + 6, h.Sim.Staff.Count);
        Assert.Equal(4, h.Sim.Staff.Count(s => s.TemporaryKind == "bank" && s.Role == StaffRole.Nurse));
        Assert.True(h.Sim.Balance <= balance - HospitalSimulation.BankStaffCost);
        h.RunFor(TimeSpan.FromHours(12));
        Assert.Equal(before, h.Sim.Staff.Count);
    }

    [Fact]
    public void Agency_staff_can_be_any_role()
    {
        var h = new SimulationHarness(seed: 4);
        h.Sim.RunCheat("money 100000");
        Assert.True(h.Sim.TakeSurgeAction(SurgeAction.AgencyStaff, StaffRole.Porter));
        Assert.Single(h.Sim.Staff, s => s.TemporaryKind == "agency" && s.Role == StaffRole.Porter);
    }

    [Fact]
    public void A_divert_sends_most_ambulances_elsewhere_and_only_once_a_day()
    {
        var h = new SimulationHarness(seed: 4);
        Assert.True(h.Sim.TakeSurgeAction(SurgeAction.AmbulanceDivert));
        Assert.NotNull(h.Sim.DivertUntil);
        Assert.False(h.Sim.TakeSurgeAction(SurgeAction.AmbulanceDivert));
        Assert.Contains(h.Sim.News(), n => n.Contains("on divert", StringComparison.Ordinal));
        h.RunFor(TimeSpan.FromHours(4.1));
        Assert.Null(h.Sim.DivertUntil);
        Assert.False(h.Sim.SurgeOptions().Single(o => o.Action == SurgeAction.AmbulanceDivert).Available);
    }

    [Fact]
    public void Swings_and_surge_actions_survive_save_and_load()
    {
        var h = new SimulationHarness(seed: 4, seasons: true, swings: DemandSwings.Wild, epidemics: false);
        h.Sim.RunCheat("money 100000");
        h.Sim.TakeSurgeAction(SurgeAction.BankStaff);
        h.Sim.TakeSurgeAction(SurgeAction.AmbulanceDivert);
        var json = SaveSerializer.Serialize(new SaveGame { Clock = h.Clock.CaptureState(), Layout = h.Sim.CaptureLayout(), People = h.Sim.CapturePeople() });
        var save = SaveSerializer.Deserialize(json);
        var to = new SimulationHarness(seed: 99);
        to.Clock.RestoreState(save.Clock);
        to.Sim.RestoreLayout(save.Layout!);
        to.Sim.RestorePeople(save.People!);
        Assert.Equal(DemandSwings.Wild, to.Sim.SwingChoice);
        Assert.False(to.Sim.EpidemicsChoice);
        Assert.Equal(h.Sim.DivertUntil, to.Sim.DivertUntil);
        Assert.Equal(6, to.Sim.Staff.Count(s => s.TemporaryUntil is not null));
        Assert.Equal(h.Sim.DemandMultiplier(h.Sim.Now.AddDays(3)), to.Sim.DemandMultiplier(h.Sim.Now.AddDays(3)), 9);
    }

    [Fact]
    public void Busy_days_bring_more_patients_through_the_door()
    {
        int Arrivals(DemandSwings swings, int seed)
        {
            var h = new SimulationHarness(seed: seed, arrivals: true, seasons: true, swings: swings, start: new DateTime(2027, 1, 4, 0, 0, 0));
            h.RunFor(TimeSpan.FromDays(1));
            return h.Sim.Stats.ArrivalsTotal;
        }

        // Find a quiet and a busy day in a Wild game, and check far more come on the busy one.
        var sim = new SimulationHarness(seed: 31, seasons: true, swings: DemandSwings.Wild).Sim;
        var demand = sim.DemandMultiplier(new DateTime(2027, 1, 4, 12, 0, 0));
        var steady = Arrivals(DemandSwings.Steady, 31);
        var wild = Arrivals(DemandSwings.Wild, 31);
        Assert.InRange(wild, steady * demand * 0.6, (steady * demand * 1.6) + 5);
    }
}
