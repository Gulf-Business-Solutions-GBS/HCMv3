using System;
using System.Linq;
using System.Threading.Tasks;
using Abp.Domain.Repositories;
using HCMv3.SystemSettings.Services;
using HCMv3.TimeManagement;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.ProjectManagement.Services;

/// <summary>
/// Calendar Days and Work Days of an Employee Project detail row, ported from the legacy XAF non-persistent
/// getters <c>EmployeeProjectDetail.CalendarDays</c> and <c>EmployeeProjectDetail.WorkDays</c>.
/// </summary>
public interface IEmployeeProjectDayCalculator : Abp.Domain.Services.IDomainService
{
    /// <summary>Legacy <c>CalendarDays</c>: EndDate - StartDate + 1.</summary>
    double CalculateCalendarDays(DateTime startDate, DateTime endDate);

    /// <summary>
    /// Legacy <c>WorkDays</c>: sum of (working day + public holiday + rest day) over the employee's time
    /// register rows inside the range. The working-day figure is <c>ApprovedActualWorkingDay</c> when the
    /// tenant's <c>EnableTimeRegisterApproval</c> time setting is on, otherwise <c>ActualWorkingDay</c>.
    /// </summary>
    Task<double> CalculateWorkDaysAsync(int employeeId, DateTime startDate, DateTime endDate);
}

public class EmployeeProjectDayCalculator : HCMv3DomainServiceBase, IEmployeeProjectDayCalculator
{
    private readonly IRepository<TimeRegister> _timeRegisterRepository;
    private readonly ISysSettingsAccessor _sysSettingsAccessor;

    public EmployeeProjectDayCalculator(
        IRepository<TimeRegister> timeRegisterRepository,
        ISysSettingsAccessor sysSettingsAccessor)
    {
        _timeRegisterRepository = timeRegisterRepository;
        _sysSettingsAccessor = sysSettingsAccessor;
    }

    public double CalculateCalendarDays(DateTime startDate, DateTime endDate)
    {
        if (startDate == default || endDate == default)
        {
            return 0;
        }

        return (endDate.Date - startDate.Date).TotalDays + 1;
    }

    public async Task<double> CalculateWorkDaysAsync(int employeeId, DateTime startDate, DateTime endDate)
    {
        // Legacy guard: default dates give 0 rather than querying.
        if (employeeId <= 0 || startDate == default || endDate == default)
        {
            return 0;
        }

        var timeSettings = await _sysSettingsAccessor.GetTimeSettingsAsync();
        var useApproved = timeSettings != null && timeSettings.EnableTimeRegisterApproval;

        var from = startDate.Date;
        var to = endDate.Date;
        var query = _timeRegisterRepository.GetAll()
            .Where(r => r.EmployeeId == employeeId && r.DayDate >= from && r.DayDate <= to);

        if (useApproved)
        {
            return await query
                .Where(r => r.ApprovedActualWorkingDay != 0 || r.PublicHoliday == 1 || r.RestDay == 1)
                .SumAsync(r => (double?)(r.ApprovedActualWorkingDay + r.PublicHoliday + r.RestDay)) ?? 0;
        }

        return await query
            .Where(r => r.ActualWorkingDay != 0 || r.PublicHoliday == 1 || r.RestDay == 1)
            .SumAsync(r => (double?)(r.ActualWorkingDay + r.PublicHoliday + r.RestDay)) ?? 0;
    }
}
