using System;
using System.Linq;
using System.Threading.Tasks;
using Abp.Domain.Repositories;
using HCMv3.PayrollManagement.PayrollLock;
using HCMv3.PayrollManagement.Services;
using HCMv3.PersonnelAdministration;

namespace HCMv3.PayrollManagement;

/// <summary>
/// Legacy <c>uscSalaryRegisterDelete.ascx.cs</c> lines 831-878 (STEP 4, "Validation Check for EmployeeAbsence"
/// region at lines 854-877): when an off-cycle salary register whose reason is set and is NOT End Of Service is
/// deleted, every Pay-In-Advance leave of that employee whose <c>PaymentDate</c> equals the register's
/// <c>OffCyclePaymentDate</c> and is flagged <c>AdvanceLeavePaid</c> gets the flag cleared, so the leave is
/// paid again by the next Advance Leave off-cycle run.
///
/// <para><b>No business logic on the way.</b> Legacy writes the flag with raw SQL
/// (<c>Update EmployeeAbsence SET AdvanceLeavePaid = 0 WHERE OID = ...</c>, line 866) precisely so nothing else
/// fires (its commented-out <c>StopRetroEffect = true</c> at line 868 shows the intent). The Application layer
/// cannot issue SQL, so this goes through the repository and marks the row <c>StopRetroEffect</c> via
/// <see cref="IPayrollRetroTrigger.MarkStopRetroEffect"/> so the payroll recalculation date does not move.
/// There is no mechanism to suppress the leave business-rule hook; with no rule armed on the leave it is a
/// single cache read.</para>
///
/// <para>Legacy counts the reverted rows (<c>revertedAdvanceLeavePaidCount</c>) but never reports them -- the
/// message that would have shown counts is commented out at lines 910-917.</para>
/// </summary>
public static class AdvanceLeavePaidReset
{
    /// <summary>
    /// Clears <c>AdvanceLeavePaid</c> for the leaves paid by the deleted register. Returns the number of leaves
    /// reverted. Does nothing (returns 0) for a Regular register, for a register with no reason, and for an
    /// End Of Service register -- legacy lines 831-833.
    /// </summary>
    public static async Task<int> ResetForDeletedRegisterAsync(
        IRepository<EmployeeAbsence> employeeAbsenceRepository,
        IPayrollRetroTrigger retroTrigger,
        int employeeId,
        PayrollRunType payrollRunType,
        string payrollReasonTypeNameEn,
        DateTime offCyclePaymentDate,
        IAdvanceLeavePaidFlagWriter flagWriter = null)
    {
        if (employeeAbsenceRepository == null)
        {
            return 0;
        }

        // Legacy lines 831-833: OffCycle, PayrollReasonType != null, PayrollReasonType.NameEn != endOfServiceOffcycle.
        if (payrollRunType != PayrollRunType.OffCycle
            || payrollReasonTypeNameEn == null
            || payrollReasonTypeNameEn == PayrollOffCycleReasons.EndOfService)
        {
            return 0;
        }

        // Legacy lines 855-862.
        var advancePaidLeaves = employeeAbsenceRepository.GetAll()
            .Where(r => r.EmployeeId == employeeId
                        && r.LeavePaymentType == LeavePaymentType.PayInAdvance
                        && r.PaymentDate == offCyclePaymentDate
                        && r.AdvanceLeavePaid)
            .ToList();

        // Legacy line 866 is raw SQL so nothing fires; the writer does the same (no business-rule hook, no
        // payroll-lock guard). The tracked-entity path below is kept only for callers without a writer.
        if (flagWriter != null)
        {
            return await flagWriter.ClearAdvanceLeavePaidAsync(advancePaidLeaves.Select(l => l.Id).ToList());
        }

        // Legacy lines 864-871.
        foreach (var leave in advancePaidLeaves)
        {
            leave.AdvanceLeavePaid = false;
            retroTrigger?.MarkStopRetroEffect(leave);
            await employeeAbsenceRepository.UpdateAsync(leave);
        }

        return advancePaidLeaves.Count;
    }

    /// <summary>
    /// Legacy <c>uscSalaryRegisterDelete.ascx.cs</c> lines 837-851 ("Validation Check for EmployeePayment"), same
    /// guard as above (lines 831-833): deleting an off-cycle register (reason set, not End Of Service) deletes the
    /// employee's 2005 Advance Payment Deduction rows the run posted -- every row of wage code 2005 whose
    /// <c>OffCyclePaymentDate</c> equals the register's. Without this the advance would still be recovered in
    /// the following regular months although the off-cycle that paid it is gone. Returns the number deleted.
    /// </summary>
    public static async Task<int> DeleteAdvanceRecoveryForDeletedRegisterAsync(
        IRepository<EmployeePayment> employeePaymentRepository,
        int employeeId,
        PayrollRunType payrollRunType,
        string payrollReasonTypeNameEn,
        DateTime offCyclePaymentDate)
    {
        if (employeePaymentRepository == null)
        {
            return 0;
        }

        if (payrollRunType != PayrollRunType.OffCycle
            || payrollReasonTypeNameEn == null
            || payrollReasonTypeNameEn == PayrollOffCycleReasons.EndOfService)
        {
            return 0;
        }

        // Legacy lines 838-843.
        var recoveryRows = employeePaymentRepository.GetAll()
            .Where(r => r.EmployeeId == employeeId
                        && r.WageType != null
                        && r.WageType.Code == "2005"
                        && r.OffCyclePaymentDate == offCyclePaymentDate)
            .ToList();

        // Legacy lines 845-850.
        foreach (var row in recoveryRows)
        {
            await employeePaymentRepository.DeleteAsync(row);
        }

        return recoveryRows.Count;
    }
}
