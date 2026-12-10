using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Abp.Dependency;
using Abp.Domain.Repositories;
using Abp.Timing;
using Abp.UI;
using HCMv3.PayrollManagement;
using HCMv3.PayrollManagement.Services;

namespace HCMv3.PersonnelAdministration.Services;

/// <inheritdoc cref="IEmployeeOnHoldService"/>
public class EmployeeOnHoldService : HCMv3DomainServiceBase, IEmployeeOnHoldService, ITransientDependency
{
    private readonly IRepository<EmployeeOnHold> _repository;
    private readonly IRepository<Employee> _employeeRepository;
    private readonly IRepository<PayrollControlRecord> _payrollControlRecordRepository;
    private readonly IEmployeePayrollAreaResolver _payrollAreaResolver;

    public EmployeeOnHoldService(
        IRepository<EmployeeOnHold> repository,
        IRepository<Employee> employeeRepository,
        IRepository<PayrollControlRecord> payrollControlRecordRepository,
        IEmployeePayrollAreaResolver payrollAreaResolver)
    {
        _repository = repository;
        _employeeRepository = employeeRepository;
        _payrollControlRecordRepository = payrollControlRecordRepository;
        _payrollAreaResolver = payrollAreaResolver;
    }

    /// <inheritdoc/>
    public async Task ValidateAsync(EmployeeOnHold entity)
    {
        // Legacy EmployeeOnHold.PerformValidations, check for check and in the same order.
        if (entity.EmployeeId <= 0)
        {
            throw new UserFriendlyException(L("EmployeeCannotBeBlank"));
        }

        if (entity.StartDate == default)
        {
            throw new UserFriendlyException(L("HoldStartDateCannotBeNull"));
        }

        if (entity.EndDate == default)
        {
            throw new UserFriendlyException(L("HoldEndDateCannotBeNull"));
        }

        if (entity.EndDate < entity.StartDate)
        {
            throw new UserFriendlyException(L("EndDateCannotBeEarlierThanStartDate"));
        }

        // A hold always covers whole payroll months: start on the 1st, end on the last day of the month.
        entity.StartDate = new DateTime(entity.StartDate.Year, entity.StartDate.Month, 1);
        entity.EndDate = new DateTime(
            entity.EndDate.Year,
            entity.EndDate.Month,
            DateTime.DaysInMonth(entity.EndDate.Year, entity.EndDate.Month));

        // Legacy: !(r.StartDate > this.EndDate || r.EndDate < this.StartDate), same employee, not itself.
        var overlaps = _repository.GetAll()
            .Any(o => o.Id != entity.Id
                      && o.EmployeeId == entity.EmployeeId
                      && o.StartDate.Date <= entity.EndDate.Date
                      && o.EndDate.Date >= entity.StartDate.Date);

        if (overlaps)
        {
            var employee = _employeeRepository.GetAll()
                .Where(e => e.Id == entity.EmployeeId)
                .Select(e => new { e.Code, e.FullNameEn })
                .FirstOrDefault();

            throw new UserFriendlyException(L(
                "OnHoldConflictFoundForEmployee",
                employee == null ? string.Empty : $"{employee.Code} - {employee.FullNameEn}"));
        }

        // Legacy: the hold may not end before the month the employee's payroll area is currently processing
        // (Employee.CurrentPayrollArea -> PayrollControlRecord.CalendarMonthStart). No payroll area or no
        // control record means nothing to check, as in legacy.
        var payrollArea = await _payrollAreaResolver.GetEmployeePayrollAreaAsync(entity.EmployeeId, Clock.Now.Date);
        if (payrollArea == null)
        {
            return;
        }

        var calendarMonthStart = _payrollControlRecordRepository.GetAll()
            .Where(r => r.PayrollAreaId == payrollArea.Id)
            .OrderByDescending(r => r.CalendarMonthStart)
            .Select(r => r.CalendarMonthStart)
            .FirstOrDefault();

        if (calendarMonthStart != default && calendarMonthStart.Date > entity.EndDate.Date)
        {
            throw new UserFriendlyException(L(
                "HoldDatesCannotBeBeforePayrollControlRecordDate",
                calendarMonthStart.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
                payrollArea.Name));
        }
    }
}
