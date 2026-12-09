using System;
using System.Linq;
using Abp.Domain.Repositories;
using HCMv3.PersonnelAdministration;

namespace HCMv3.PayrollManagement.Services;

/// <summary>
/// Legacy <c>EmployeeCalculatedPayService.AllowToCalculate</c> (legacy
/// <c>HCM10.PayrollEngine/EmployeeCalculatedPayService.cs</c> lines 1164-1197).
///
/// <para><b>Where legacy uses it.</b> Exactly one live caller per register target: <c>GetSocialSecurityDed</c>
/// (legacy lines 3025-3030) and its simulation copy <c>GetSocialSecurityDed_Simu</c> (legacy lines 6966-6971),
/// both only for an End Of Service off-cycle, both passing <c>payEndDate</c>. It is NOT a gate in front of every
/// wage code; see <see cref="SocialSecurityDeductionCalculatorBase"/>.</para>
///
/// <para>Legacy semantics, preserved exactly: find the most recent <see cref="EmployeeRejoin"/> starting on or
/// before <c>date</c> (ignoring the SQL minimum sentinel, legacy line 1172); if there is none, take any
/// un-revoked <see cref="EmployeeSeparation"/>, otherwise take one whose <c>LastDayInService</c> is on or after
/// the rejoin date. If such a separation exists and the MONTH END of its <c>LastDayInService</c> is before
/// <c>date</c>, the answer is <c>false</c>. Legacy swallows any exception and answers <c>true</c>
/// (lines 1192-1195); preserved.</para>
///
/// <para>Legacy's <c>payrollRunType</c>/<c>offCycleEndDate</c>/<c>offCycleReasons</c> parameters are declared
/// but never read in its body -- not ported. Legacy reads <c>EmployeeRejoin.StartDate</c>; this port's entity
/// calls the same field <c>RejoinDate</c>.</para>
/// </summary>
public static class EmployeeServiceEndGate
{
    /// <summary>
    /// <c>true</c> when the wage may be calculated for <paramref name="date"/>. A missing repository (hand-built
    /// test doubles) is treated like legacy's swallowed exception: allowed.
    /// </summary>
    public static bool AllowToCalculate(
        IRepository<EmployeeRejoin> rejoinRepository,
        IRepository<EmployeeSeparation> separationRepository,
        int employeeId,
        DateTime date)
    {
        if (rejoinRepository == null || separationRepository == null)
        {
            return true;
        }

        try
        {
            // Legacy line 1172 guards against SqlDateTime.MinValue (1753-01-01); this port stores unset dates
            // as default(DateTime), so both sentinels are excluded.
            var sqlMinDate = new DateTime(1753, 1, 1);

            var rejoin = rejoinRepository.GetAll()
                .Where(r => r.EmployeeId == employeeId
                            && r.RejoinDate != default(DateTime)
                            && r.RejoinDate != sqlMinDate
                            && r.RejoinDate <= date)
                .OrderByDescending(r => r.RejoinDate)
                .FirstOrDefault();

            EmployeeSeparation separation;
            if (rejoin == null)
            {
                separation = separationRepository.GetAll()
                    .Where(s => s.EmployeeId == employeeId && s.RevokeDate == null)
                    .OrderBy(s => s.Id)
                    .FirstOrDefault();
            }
            else
            {
                separation = separationRepository.GetAll()
                    .Where(s => s.EmployeeId == employeeId
                                         && s.RevokeDate == null
                                         && s.LastDayInService >= rejoin.RejoinDate)
                    .OrderBy(s => s.Id)
                    .FirstOrDefault();
            }

            if (separation == null)
            {
                return true;
            }

            var allowUptoDate = new DateTime(
                separation.LastDayInService.Year,
                separation.LastDayInService.Month,
                DateTime.DaysInMonth(separation.LastDayInService.Year, separation.LastDayInService.Month));

            return allowUptoDate >= date;
        }
        catch (Exception)
        {
            // Legacy lines 1192-1195: exception swallowed, allowToCalculate stays true.
            return true;
        }
    }
}
