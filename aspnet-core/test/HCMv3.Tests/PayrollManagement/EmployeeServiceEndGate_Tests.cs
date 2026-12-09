using System;
using System.Collections.Generic;
using System.Linq;
using HCMv3.PayrollManagement.Services;
using HCMv3.PersonnelAdministration;
using Shouldly;
using Xunit;
using static HCMv3.Tests.PayrollManagement.PayrollEngineFakes;

namespace HCMv3.Tests.PayrollManagement;

/// <summary>
/// <see cref="EmployeeServiceEndGate"/> -- legacy <c>EmployeeCalculatedPayService.AllowToCalculate</c>
/// (legacy lines 1164-1197). Moved out of <see cref="WageTypeCalculatorResolver"/> (where it used to gate every
/// wage code) because legacy's only live caller is <c>GetSocialSecurityDed</c> (lines 3025-3030).
/// </summary>
// ReSharper disable once InconsistentNaming
public class EmployeeServiceEndGate_Tests
{
    private const int EmployeeId = 7;
    private static readonly DateTime Date = new DateTime(2025, 3, 31);

    private static bool Allow(
        IEnumerable<EmployeeSeparation> separations = null,
        IEnumerable<EmployeeRejoin> rejoins = null,
        DateTime? date = null)
    {
        return EmployeeServiceEndGate.AllowToCalculate(
            Repo(rejoins ?? Enumerable.Empty<EmployeeRejoin>()),
            Repo(separations ?? Enumerable.Empty<EmployeeSeparation>()),
            EmployeeId,
            date ?? Date);
    }

    private static EmployeeSeparation Separation(DateTime lastDayInService, int employeeId = EmployeeId, DateTime? revokeDate = null, int id = 1)
    {
        return new EmployeeSeparation
        {
            Id = id, TenantId = 1, EmployeeId = employeeId,
            LastDayInService = lastDayInService,
            RevokeDate = revokeDate
        };
    }

    private static EmployeeRejoin Rejoin(int id, DateTime rejoinDate)
    {
        return new EmployeeRejoin { Id = id, TenantId = 1, EmployeeId = EmployeeId, RejoinDate = rejoinDate };
    }

    [Fact]
    public void Should_Allow_When_There_Is_No_Separation()
    {
        Allow().ShouldBeTrue();
    }

    [Fact]
    public void Should_Refuse_When_The_Separation_Month_Ended_Before_The_Date()
    {
        Allow(new[] { Separation(new DateTime(2025, 2, 10)) }).ShouldBeFalse();
    }

    [Fact]
    public void Should_Allow_Within_The_Separation_Month()
    {
        // Legacy compares the MONTH END of LastDayInService (line 1187).
        Allow(new[] { Separation(new DateTime(2025, 3, 10)) }).ShouldBeTrue();
    }

    [Fact]
    public void Should_Ignore_A_Revoked_Separation()
    {
        Allow(new[] { Separation(new DateTime(2025, 2, 10), revokeDate: new DateTime(2025, 2, 20)) }).ShouldBeTrue();
    }

    [Fact]
    public void Should_Ignore_Another_Employees_Separation()
    {
        Allow(new[] { Separation(new DateTime(2025, 2, 10), employeeId: EmployeeId + 1) }).ShouldBeTrue();
    }

    [Fact]
    public void Should_Allow_A_Rejoiner_Whose_Old_Separation_Predates_The_Rejoin()
    {
        Allow(new[] { Separation(new DateTime(2024, 6, 30)) }, new[] { Rejoin(1, new DateTime(2025, 1, 1)) })
            .ShouldBeTrue();
    }

    [Fact]
    public void Should_Refuse_A_Rejoiner_Who_Separated_Again_In_An_Earlier_Month()
    {
        Allow(new[] { Separation(new DateTime(2025, 2, 10)) }, new[] { Rejoin(1, new DateTime(2025, 1, 1)) })
            .ShouldBeFalse();
    }

    [Fact]
    public void Should_Ignore_A_Rejoin_Dated_After_The_Date()
    {
        Allow(new[] { Separation(new DateTime(2025, 1, 15)) }, new[] { Rejoin(1, new DateTime(2025, 6, 1)) })
            .ShouldBeFalse();
    }

    [Fact]
    public void Should_Ignore_Sentinel_Rejoin_Dates()
    {
        // Legacy line 1172 (SqlDateTime.MinValue); this port also treats default(DateTime) as unset.
        Allow(
                new[] { Separation(new DateTime(2025, 2, 10)) },
                new[] { Rejoin(1, new DateTime(1753, 1, 1)), Rejoin(2, default(DateTime)) })
            .ShouldBeFalse();
    }

    [Fact]
    public void Should_Use_The_Earliest_Unrevoked_Separation_Whatever_The_Row_Order()
    {
        // Legacy line 1181 takes the first un-revoked separation (Oid order). Listed newest first here.
        Allow(new[]
        {
            Separation(new DateTime(2025, 3, 10), id: 2),
            Separation(new DateTime(2025, 1, 10), id: 1)
        }).ShouldBeFalse();
    }

    [Fact]
    public void Should_Allow_When_The_Repositories_Are_Not_Available()
    {
        EmployeeServiceEndGate.AllowToCalculate(null, null, EmployeeId, Date).ShouldBeTrue();
    }
}
