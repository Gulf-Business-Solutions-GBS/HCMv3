using System;
using Abp.Timing;
using HCMv3.Timing;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.Timing;

// ReSharper disable once InconsistentNaming
public class HCMv3ClockProvider_Tests : AppTestBase
{
    [Fact]
    public void Should_Be_The_Application_Clock_Provider()
    {
        Clock.Provider.ShouldBeOfType<HCMv3ClockProvider>();
        Clock.SupportsMultipleTimezone.ShouldBeFalse();
        Clock.Kind.ShouldBe(DateTimeKind.Unspecified);
    }

    [Fact]
    public void Should_Reset_A_Shifted_Empty_Date_To_The_Exact_Minimum()
    {
        // What a browser round trip of 01/01/0001 produces for Kuwait: 23:48 the same day.
        var shifted = new DateTime(1, 1, 1, 23, 48, 0);

        Clock.Normalize(shifted).ShouldBe(DateTime.MinValue);
    }

    [Fact]
    public void Should_Leave_The_Exact_Minimum_Alone()
    {
        Clock.Normalize(DateTime.MinValue).ShouldBe(DateTime.MinValue);
    }

    [Fact]
    public void Should_Leave_Real_Dates_And_Times_Untouched()
    {
        var leaveStart = new DateTime(2026, 12, 5, 8, 0, 0);
        var leaveEnd = new DateTime(2026, 12, 5, 10, 0, 0);

        Clock.Normalize(leaveStart).ShouldBe(leaveStart);
        Clock.Normalize(leaveEnd).ShouldBe(leaveEnd);
        Clock.Normalize(new DateTime(1900, 1, 1)).ShouldBe(new DateTime(1900, 1, 1));
    }
}
