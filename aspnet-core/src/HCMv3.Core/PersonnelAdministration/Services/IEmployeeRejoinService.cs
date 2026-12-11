using System;
using System.Threading.Tasks;
using Abp.Domain.Services;

namespace HCMv3.PersonnelAdministration.Services;

/// <summary>
/// The values of one <see cref="EmployeeRejoin"/> that its side effects depend on: as it is being saved, or as it
/// was last saved (legacy's <c>prevXxx</c> fields, captured in <c>OnLoaded</c>).
/// </summary>
public class EmployeeRejoinValues
{
    public int EmployeeId { get; set; }

    /// <summary>Legacy <c>StartDate</c>.</summary>
    public DateTime RejoinDate { get; set; }

    public bool CreateNewEmployeeCode { get; set; }

    public bool CarryForwardLeaveBalance { get; set; }

    public bool CarryForwardTicketBalance { get; set; }

    public bool CarryForwardIndemnityBalance { get; set; }

    public bool CarryForwardLoanBalance { get; set; }

    public static EmployeeRejoinValues From(EmployeeRejoin rejoin)
    {
        return new EmployeeRejoinValues
        {
            EmployeeId = rejoin.EmployeeId,
            RejoinDate = rejoin.RejoinDate.Date,
            CreateNewEmployeeCode = rejoin.CreateNewEmployeeCode,
            CarryForwardLeaveBalance = rejoin.CarryForwardLeaveBalance,
            CarryForwardTicketBalance = rejoin.CarryForwardTicketBalance,
            CarryForwardIndemnityBalance = rejoin.CarryForwardIndemnityBalance,
            CarryForwardLoanBalance = rejoin.CarryForwardLoanBalance
        };
    }
}

/// <summary>
/// The old employee's balances a rejoin either carries forward or zeroes, read exactly as the save reads them (the
/// FIRST annual leave "1" quota, the FIRST indemnity quota, the FIRST own ticket "1" quota, and every loan with a
/// balance still due). A balance is null when the employee has no such quota, so the save touches nothing for it.
/// </summary>
public class EmployeeRejoinBalances
{
    public int EmployeeId { get; set; }

    public string EmployeeCode { get; set; }

    public string EmployeeFullNameEn { get; set; }

    public DateTime JoiningDate { get; set; }

    public EmployeeStatus Status { get; set; }

    /// <summary>Legacy <c>EmployeeAbsenceQuota.QuotaBalance</c> of annual leave, rounded to 2.</summary>
    public double? LeaveBalance { get; set; }

    /// <summary>Legacy <c>EmployeeTicketQuota.QuotaBalance</c> of the own ticket, rounded to 3.</summary>
    public double? TicketBalance { get; set; }

    /// <summary>Legacy <c>EmployeeGratuityQuota.QuotaBalance</c>, rounded to 3.</summary>
    public double? IndemnityBalance { get; set; }

    /// <summary>How many loans still have a balance due.</summary>
    public int OpenLoanCount { get; set; }

    /// <summary>Σ <c>BalanceDueAmount</c> of those loans.</summary>
    public double OpenLoanBalance { get; set; }

    /// <summary>Σ <c>FixedAmount</c> (monthly instalment) of those loans: the merged loan's instalment on a new code.</summary>
    public double OpenLoanInstallment { get; set; }
}

/// <summary>
/// Legacy <c>EmployeeRejoin.OnSaving</c> / <c>OnDeleting</c>: the checks and side effects of saving or deleting a
/// rejoin. See <see cref="EmployeeRejoinService"/>.
///
/// <para>The caller runs everything in one unit of work, so a rejoin and all it writes are saved together or not
/// at all. Pass <c>previous</c> = null for a new rejoin (legacy's <c>Oid == -1</c>).</para>
/// </summary>
public interface IEmployeeRejoinService : IDomainService
{
    /// <summary>
    /// Legacy <c>PerformValidations</c>: refuses the save when the entry as it was loaded can no longer be changed,
    /// or when the new values clash with a later exit, Full &amp; Final, payroll run or rejoin.
    /// </summary>
    Task ValidateSaveAsync(EmployeeRejoinValues current, EmployeeRejoinValues previous, int? rejoinId);

    /// <summary>
    /// Legacy <c>UpdatePreviousValues</c> then <c>SaveEmployeeInformation</c>: undoes what the previous save wrote,
    /// then reactivates the employee or creates the new one, and zeroes or carries forward the balances.
    /// Returns the new employee's id when one was created.
    /// </summary>
    Task<int?> ApplyAsync(EmployeeRejoinValues current, EmployeeRejoinValues previous);

    /// <summary>Legacy <c>OnDeleting</c> -> <c>ValidatePreviousEntry</c>.</summary>
    Task ValidateDeleteAsync(EmployeeRejoinValues previous, int rejoinId);

    /// <summary>Legacy <c>OnDeleting</c> -> <c>UpdatePreviousValues</c>.</summary>
    Task UndoAsync(EmployeeRejoinValues previous);

    /// <summary>
    /// The balances a rejoin of <paramref name="employeeId"/> would carry forward or zero, read as
    /// <see cref="ApplyAsync"/> reads them. Null when the employee does not exist.
    /// </summary>
    Task<EmployeeRejoinBalances> GetBalancesAsync(int employeeId);

    /// <summary>
    /// The balances as they were before the saved rejoin <paramref name="saved"/> zeroed them, for its Edit dialog:
    /// each balance that rejoin set to zero is read from its zeroing record (which holds exactly the balance it
    /// zeroed, and is what a re-save undoes and zeroes again); every other balance is read as
    /// <see cref="GetBalancesAsync"/> reads it.
    /// </summary>
    Task<EmployeeRejoinBalances> GetBalancesBeforeAsync(EmployeeRejoinValues saved);
}
