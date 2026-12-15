namespace HCMv3.PayrollManagement.Dto;

/// <summary>
/// Output of <c>GetEmployeeWageAccountForEdit</c>.
/// </summary>
public class GetEmployeeWageAccountForEditOutput
{
    public CreateOrEditEmployeeWageAccountDto EmployeeWageAccount { get; set; }

    public string EmployeeCode { get; set; }

    public string EmployeeFullNameEn { get; set; }
}
