using System.Collections.Generic;
using System.Threading.Tasks;
using HCMv3.PersonnelAdministration;

namespace HCMv3.PayrollManagement.Services;

/// <summary>
/// Sets <see cref="EmployeeAbsence.AdvanceLeavePaid"/> for the payroll engine WITHOUT going through the entity
/// change pipeline.
///
/// <para><b>Why this exists.</b> Legacy <c>HCM10.PayrollEngine/EmployeeLeavePayService.cs</c> line 235 flags
/// advance-paid leaves with raw SQL (<c>Update EmployeeAbsence SET AdvanceLeavePaid = 1 WHERE OID = ...</c>)
/// and its 2024.10.05 comment (lines 237-241) says why: only the flag may change, no business logic may
/// fire. In this port a tracked-entity update raises ABP's <c>EntityUpdating</c> event at <c>SaveChanges</c>,
/// which runs <see cref="HCMv3.PersonnelAdministration.BusinessRules.EmployeeAbsenceBusinessRuleHook"/> (registered in
/// <c>HCMv3CoreModule.RegisterBusinessRuleEntityHooks</c>) and so every tenant leave rule armed on
/// BeforeSave/OnValidate/AfterSave. A payroll run must not trigger those.</para>
///
/// <para><b>Contract.</b> The implementation writes the column directly in the database, in the current unit
/// of work's transaction, honouring the tenant and soft-delete filters, and touches nothing else -- not the
/// audit columns, not the change tracker. Callers must therefore NOT also set the property on a tracked
/// <see cref="EmployeeAbsence"/>, or EF would write it (and raise the event) at <c>SaveChanges</c> anyway.
/// Implemented in the EntityFrameworkCore layer, because a set-based update is an EF capability Core does
/// not own.</para>
/// </summary>
public interface IAdvanceLeavePaidFlagWriter
{
    /// <summary>
    /// Sets <c>AdvanceLeavePaid = true</c> on the given <see cref="EmployeeAbsence"/> rows. Returns the number
    /// of rows written.
    /// </summary>
    Task<int> MarkAdvanceLeavePaidAsync(IReadOnlyCollection<int> employeeAbsenceIds);

    /// <summary>
    /// Sets <c>AdvanceLeavePaid = false</c> on the given rows -- legacy <c>uscSalaryRegisterDelete.ascx.cs</c> line 866
    /// (<c>Update EmployeeAbsence SET AdvanceLeavePaid = 0 WHERE OID = ...</c>), used when an off-cycle register is
    /// deleted. Same contract: no business-rule hook, no payroll-lock guard, no audit columns. Returns rows written.
    /// </summary>
    Task<int> ClearAdvanceLeavePaidAsync(IReadOnlyCollection<int> employeeAbsenceIds);
}
