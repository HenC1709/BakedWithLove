using System.Globalization;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Scheduling;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace BakedWithLove.Api.Data.Configurations;

internal static class ScheduleConfiguration
{
    private const string Hours = "(Opens IS NULL AND Closes IS NULL) OR " +
        "(typeof(Opens) = 'integer' AND typeof(Closes) = 'integer' AND Opens >= 0 AND Opens < Closes AND Closes < 1440)";

    private static readonly ValueConverter<string?, int> Minutes = new(
        value => (int)TimeOnly.ParseExact(value!, "HH:mm", CultureInfo.InvariantCulture).ToTimeSpan().TotalMinutes,
        value => TimeOnly.FromTimeSpan(TimeSpan.FromMinutes(value)).ToString("HH:mm", CultureInfo.InvariantCulture));

    public static void Configure(ModelBuilder model)
    {
        var week = model.Entity<WeeklyDay>();
        week.ToTable("WeeklyDays", t =>
        {
            t.HasCheckConstraint("CK_Week_Day", "typeof(Weekday) = 'integer' AND Weekday BETWEEN 0 AND 6");
            t.HasCheckConstraint("CK_Week_Hours", Hours);
        });
        week.Property<Guid>("RevisionId");
        week.HasKey("RevisionId", nameof(WeeklyDay.Weekday));
        week.HasOne<Revision>().WithMany().HasForeignKey("RevisionId").OnDelete(DeleteBehavior.Cascade);
        week.Property(x => x.Opens).HasConversion(Minutes);
        week.Property(x => x.Closes).HasConversion(Minutes);

        var special = model.Entity<SpecialDay>();
        special.ToTable("SpecialDays", t =>
        {
            t.HasCheckConstraint("CK_Special_Date", "length(LocalDate) = 10 AND substr(LocalDate,1,4) <> '0000' " +
                "AND date(LocalDate,'+0 days') IS LocalDate");
            t.HasCheckConstraint("CK_Special_Hours", Hours);
            t.HasCheckConstraint("CK_Special_Cuts",
                "(MiddayStarts IS NULL OR (typeof(MiddayStarts) = 'integer' AND MiddayStarts BETWEEN 0 AND 1439)) AND " +
                "(AfternoonStarts IS NULL OR (typeof(AfternoonStarts) = 'integer' AND AfternoonStarts BETWEEN 0 AND 1439)) AND " +
                "MiddayStarts < AfternoonStarts");
            t.HasCheckConstraint("CK_Special_Change",
                "(Closed = 1 AND Opens IS NULL AND MiddayStarts IS NULL AND AfternoonStarts IS NULL) OR " +
                "(Closed = 0 AND (Opens IS NOT NULL OR MiddayStarts IS NOT NULL OR AfternoonStarts IS NOT NULL))");
        });
        special.Property<Guid>("RevisionId");
        special.HasKey("RevisionId", nameof(SpecialDay.LocalDate));
        special.HasOne<Revision>().WithMany().HasForeignKey("RevisionId").OnDelete(DeleteBehavior.Cascade);
        special.Property(x => x.Opens).HasConversion(Minutes);
        special.Property(x => x.Closes).HasConversion(Minutes);
        special.Property(x => x.MiddayStarts).HasConversion(Minutes);
        special.Property(x => x.AfternoonStarts).HasConversion(Minutes);
    }
}
