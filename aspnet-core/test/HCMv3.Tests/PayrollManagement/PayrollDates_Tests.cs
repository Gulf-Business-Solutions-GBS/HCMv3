using System;
using HCMv3.PayrollManagement;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.PayrollManagement;

// ReSharper disable once InconsistentNaming
public class PayrollDates_Tests
{
    [Fact]
    public void Should_Treat_The_Exact_Minimum_As_Unset()
    {
        PayrollDates.IsUnset(DateTime.MinValue).ShouldBeTrue();
        PayrollDates.IsUnset(new DateTime(1, 1, 1)).ShouldBeTrue();
        PayrollDates.IsSet(default).ShouldBeFalse();
    }

    [Fact]
    public void Should_Treat_A_Zone_Shifted_Empty_Date_As_Unset()
    {
        PayrollDates.IsUnset(new DateTime(1, 1, 1, 23, 48, 0)).ShouldBeTrue();
        PayrollDates.IsUnset(new DateTime(1, 1, 2)).ShouldBeTrue();
    }

    [Fact]
    public void Should_Treat_Real_Dates_As_Set()
    {
        PayrollDates.IsSet(new DateTime(2026, 11, 30)).ShouldBeTrue();
        PayrollDates.IsSet(new DateTime(1900, 1, 1)).ShouldBeTrue();
    }
}
