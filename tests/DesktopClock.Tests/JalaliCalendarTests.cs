using DesktopClock.Core.Calendar;
using Xunit;

namespace DesktopClock.Tests;

/// <summary>
/// Jalali conversion tests against independently known reference dates.
/// </summary>
/// <remarks>
/// The reference values below are the ones the Iranian calendar and the
/// published Borkowski tables agree on; each was cross-checked with
/// <c>Intl.DateTimeFormat('fa-IR-u-ca-persian')</c> and with the
/// <c>jalaali-js</c> reference implementation. The edge cases are the ones a
/// naive arithmetic converter gets wrong: Nowruz landing on 20 or 22 March,
/// leap years at 33-year boundaries, and Esfand's 29/30 days.
/// </remarks>
public sealed class JalaliCalendarTests
{
    public static TheoryData<int, int, int, int, int, int> KnownDates => new()
    {
        // Nowruz falls on 20, 21 or (in the 1920s-1950s) 22 March depending on the year.
        { 1403, 1, 1, 2024, 3, 20 },

        // 1405: the year in the project's example (Thursday 26 Azar = 17 Dec 2026).
        { 1405, 9, 26, 2026, 12, 17 },
        { 1405, 1, 1, 2026, 3, 21 },

        // Neighbouring years, whose Nowruz day differs from 1405's by one.
        { 1404, 1, 1, 2025, 3, 21 },
        { 1402, 1, 1, 2023, 3, 21 },
        { 1399, 1, 1, 2020, 3, 20 },
        { 1395, 1, 1, 2016, 3, 20 },

        // The prototype of a leap year: Esfand 30 exists.
        { 1403, 12, 30, 2025, 3, 20 },
        { 1399, 12, 30, 2021, 3, 20 },

        // End of year and the first day of the next.
        { 1404, 12, 29, 2026, 3, 20 },

        // A date in the middle of the year, month boundary at 6/31 -> 7/1.
        { 1403, 6, 31, 2024, 9, 21 },
        { 1403, 7, 1, 2024, 9, 22 },

        // Gregorian new year in the middle of Dey.
        { 1403, 10, 11, 2024, 12, 31 },
        { 1403, 10, 12, 2025, 1, 1 },

        // Gregorian leap day (29 Feb 2024) is 10 Esfand 1402.
        { 1402, 12, 10, 2024, 2, 29 },

        // The supported range boundaries, verified against Chromium's
        // Intl.DateTimeFormat with the persian calendar.
        { 1178, 1, 1, 1799, 3, 21 },
        { 1633, 12, 29, 2255, 3, 20 },
    };

    [Theory]
    [MemberData(nameof(KnownDates))]
    public void ConvertsPersianToGregorian(int jy, int jm, int jd, int gy, int gm, int gd)
    {
        var persian = new JalaliDate(jy, jm, jd);
        Assert.Equal(new DateOnly(gy, gm, gd), JalaliCalendar.ToGregorian(persian));
    }

    [Theory]
    [MemberData(nameof(KnownDates))]
    public void ConvertsGregorianToPersian(int jy, int jm, int jd, int gy, int gm, int gd)
    {
        var gregorian = new DateOnly(gy, gm, gd);
        var expected = new JalaliDate(jy, jm, jd);
        Assert.Equal(expected, JalaliCalendar.FromGregorian(gregorian));
    }

    [Fact]
    public void RoundTripsEveryDayOfASupportedSpan()
    {
        // Ten years of daily round trips: this is where a wrong leap rule shows up
        // as a single shifted day rather than an obvious failure.
        var start = new DateOnly(2020, 1, 1);
        for (int day = 0; day < 3653; day++)
        {
            var gregorian = start.AddDays(day);
            var persian = JalaliCalendar.FromGregorian(gregorian);
            Assert.Equal(gregorian, JalaliCalendar.ToGregorian(persian));
        }
    }

    [Fact]
    public void PersianYearHas365Or366Days()
    {
        for (int year = 1395; year <= 1420; year++)
        {
            var first = JalaliCalendar.Nowruz(year);
            var next = JalaliCalendar.Nowruz(year + 1);
            int days = next.DayNumber - first.DayNumber;

            Assert.InRange(days, 365, 366);
            Assert.Equal(JalaliCalendar.IsLeapYear(year), days == 366);
            Assert.Equal(days, JalaliCalendar.DaysInYear(year));
        }
    }

    [Fact]
    public void NowruzFallsInMarch20To22InThisEra()
    {
        // The 33-year rule puts Nowruz on 22 March in some years of the 1920s to
        // the 1950s (1301..1338 Jalali): e.g. 22 March 1922 is 1 Farvardin 1301,
        // which is what the browser's own Persian calendar reports as well.
        bool sawTwentySecond = false;

        for (int year = 1300; year <= 1500; year++)
        {
            var nowruz = JalaliCalendar.Nowruz(year);
            Assert.Equal(3, nowruz.Month);
            Assert.InRange(nowruz.Day, 20, 22);
            sawTwentySecond |= nowruz.Day == 22;
        }

        Assert.True(sawTwentySecond);
        Assert.Equal(new DateOnly(1922, 3, 22), JalaliCalendar.Nowruz(1301));
    }

    [Fact]
    public void NowruzIsNotBoundToASingleDayOfMarch()
    {
        // The century-spanning test above would still pass if Nowruz were fixed
        // to one day, which would be wrong in every other year. The three dates
        // below are the values ICU reports for these years.
        Assert.Equal(new DateOnly(2024, 3, 20), JalaliCalendar.Nowruz(1403));
        Assert.Equal(new DateOnly(2025, 3, 21), JalaliCalendar.Nowruz(1404));
        Assert.Equal(new DateOnly(2026, 3, 21), JalaliCalendar.Nowruz(1405));
        Assert.Equal(new DateOnly(2027, 3, 21), JalaliCalendar.Nowruz(1406));
        Assert.Equal(new DateOnly(2029, 3, 20), JalaliCalendar.Nowruz(1408));
    }

    [Theory]
    [InlineData(1399, 12, 30)]
    [InlineData(1400, 12, 29)]
    [InlineData(1403, 12, 30)]
    [InlineData(1404, 12, 29)]
    [InlineData(1408, 12, 30)]
    public void LeapYearsMatchTheOfficialCalendar(int year, int lastMonth, int lastDay)
    {
        Assert.Equal(lastDay, JalaliCalendar.DaysInMonth(year, lastMonth));
        Assert.Equal(lastDay == 30, JalaliCalendar.IsLeapYear(year));
    }

    [Theory]
    [InlineData(1403, 1, 31)]
    [InlineData(1403, 6, 31)]
    [InlineData(1403, 7, 30)]
    [InlineData(1403, 11, 30)]
    [InlineData(1403, 12, 30)]
    [InlineData(1404, 12, 29)]
    public void MonthLengthsAreCorrect(int year, int month, int expected)
    {
        Assert.Equal(expected, JalaliCalendar.DaysInMonth(year, month));
    }

    [Fact]
    public void WeekdayNamesFollowTheIranianWeek()
    {
        // 26 Azar 1405 is a Thursday.
        var date = new JalaliDate(1405, 9, 26);
        Assert.Equal(DayOfWeek.Thursday, JalaliCalendar.ToGregorian(date).DayOfWeek);
        Assert.Equal("پنجشنبه", date.WeekdayName);

        // 1 Farvardin 1403 (20 March 2024) was a Wednesday.
        var nowruz = new JalaliDate(1403, 1, 1);
        Assert.Equal("چهارشنبه", nowruz.WeekdayName);

        // The Persian week starts on Saturday: 4 Farvardin 1403 was a Saturday.
        var saturday = new JalaliDate(1403, 1, 4);
        Assert.Equal("شنبه", saturday.WeekdayName);
    }

    [Fact]
    public void RejectsImpossibleDates()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new JalaliDate(1404, 12, 30)); // 1404 is not leap
        Assert.Throws<ArgumentOutOfRangeException>(() => new JalaliDate(1403, 7, 31)); // month 7 has 30 days
        Assert.Throws<ArgumentOutOfRangeException>(() => new JalaliDate(1403, 13, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new JalaliDate(1403, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new JalaliDate(1403, 1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new JalaliDate(1000, 1, 1)); // below support floor
        Assert.Throws<ArgumentOutOfRangeException>(() => new JalaliDate(1700, 1, 1)); // above support ceiling
    }

    [Fact]
    public void DayOfYearIsCumulative()
    {
        Assert.Equal(1, new JalaliDate(1403, 1, 1).DayOfYear);
        Assert.Equal(31, new JalaliDate(1403, 1, 31).DayOfYear);
        Assert.Equal(32, new JalaliDate(1403, 2, 1).DayOfYear);
        Assert.Equal(186, new JalaliDate(1403, 6, 31).DayOfYear);
        Assert.Equal(187, new JalaliDate(1403, 7, 1).DayOfYear);
        Assert.Equal(366, new JalaliDate(1403, 12, 30).DayOfYear);
    }

    [Fact]
    public void FormattingIsInvariant()
    {
        Assert.Equal("1405/09/26", new JalaliDate(1405, 9, 26).ToString());
    }

    /// <summary>
    /// The highest supported Jalali year is 1633, whose Esfand has 29 days: the
    /// year 1634 (Gregorian 2255) is outside the guaranteed range.
    /// </summary>
    [Fact]
    public void SupportedRangeEndsAtEsfandOf1633()
    {
        Assert.False(JalaliCalendar.IsLeapYear(1633));
        Assert.Equal(29, JalaliCalendar.DaysInMonth(1633, 12));
        Assert.Equal(new DateOnly(2255, 3, 20), JalaliCalendar.ToGregorian(new JalaliDate(1633, 12, 29)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new JalaliDate(1634, 1, 1));
    }

    [Fact]
    public void ConsecutiveDaysAdvanceByOneDayAcrossYearBoundaries()
    {
        // Walk across Nowruz of several years and check every step is one day.
        foreach (int year in new[] { 1399, 1403, 1404, 1408, 1410 })
        {
            var before = JalaliCalendar.ToGregorian(new JalaliDate(year, 12, JalaliCalendar.DaysInMonth(year, 12)));
            var after = JalaliCalendar.ToGregorian(new JalaliDate(year + 1, 1, 1));
            Assert.Equal(1, after.DayNumber - before.DayNumber);

            var backAgain = JalaliCalendar.FromGregorian(before.AddDays(1));
            Assert.Equal(new JalaliDate(year + 1, 1, 1), backAgain);
        }
    }
}