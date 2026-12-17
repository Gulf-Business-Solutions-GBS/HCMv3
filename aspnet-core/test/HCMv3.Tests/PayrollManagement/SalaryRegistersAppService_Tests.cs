using System;
using System.Linq;
using System.Threading.Tasks;
using Abp.UI;
using HCMv3.PayrollManagement;
using HCMv3.PayrollManagement.Dto;
using HCMv3.PersonnelAdministration;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.PayrollManagement;

// ReSharper disable once InconsistentNaming
public class SalaryRegistersAppService_Tests : PayrollManagementAppServiceTestBase
{
    private SalaryRegistersAppService CreateAppService()
    {
        return CreateService(() => new SalaryRegistersAppService(FakeRepository.For<SalaryRegister>(Context)));
    }

    private int CreateEmployee()
    {
        var nationality = new HCMv3.GeneralMasterInfo.Nationality
        {
            TenantId = AbpSession.TenantId ?? 1,
            NameEn = "N",
            NameAr = "N"
        };
        Context.Nationalities.Add(nationality);
        Context.SaveChanges();

        var entity = new Employee
        {
            TenantId = AbpSession.TenantId ?? 1,
            FirstNameEn = "F",
            LastNameEn = "L",
            FirstNameAr = "ف",
            LastNameAr = "ل",
            NationalityId = nationality.Id,
            JoiningDate = new DateTime(2020, 1, 1)
        };
        Context.Employees.Add(entity);
        Context.SaveChanges();
        return entity.Id;
    }

    private int CreatePayrollReasonType(string code)
    {
        var entity = new PayrollReasonType { TenantId = AbpSession.TenantId ?? 1, Code = code, NameEn = code, NameAr = code };
        Context.PayrollReasonTypes.Add(entity);
        Context.SaveChanges();
        return entity.Id;
    }

    private int CreateSalaryRegister(int employeeId, int payrollReasonTypeId, bool locked)
    {
        var entity = new SalaryRegister
        {
            TenantId = AbpSession.TenantId ?? 1,
            EmployeeId = employeeId,
            ForPeriod = new DateTime(2026, 1, 1),
            InPeriod = new DateTime(2026, 1, 1),
            PayrollRunType = PayrollRunType.Regular,
            PayrollResultType = PayrollResultType.Current,
            PayrollReasonTypeId = payrollReasonTypeId,
            Locked = locked
        };
        Context.SalaryRegisters.Add(entity);
        Context.SaveChanges();
        return entity.Id;
    }

    [Fact]
    public async Task Should_Create_And_Retrieve_SalaryRegister()
    {
        var employeeId = CreateEmployee();
        var reasonTypeId = CreatePayrollReasonType("SR_RT1");
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditSalaryRegisterDto
        {
            EmployeeId = employeeId,
            ForPeriod = new DateTime(2026, 1, 1),
            InPeriod = new DateTime(2026, 1, 1),
            PayrollReasonTypeId = reasonTypeId,
            Locked = false
        });

        var result = await service.GetAll(new GetAllSalaryRegistersInput { EmployeeId = employeeId });
        result.TotalCount.ShouldBe(1);
        result.Items[0].Locked.ShouldBeFalse();
    }

    /// <summary>
    /// Legacy showed <c>Employee.CurrentPayrollArea</c> on the list: the area of the org assignment in force
    /// today, filterable. An employee in another area is left out by the filter.
    /// </summary>
    [Fact]
    public async Task Should_Show_And_Filter_By_The_Employees_Current_Payroll_Area()
    {
        var tenantId = AbpSession.TenantId ?? 1;
        var period = new PayrollPeriod { TenantId = tenantId, Code = "SR-PP", NameEn = "SR-PP", NameAr = "SR-PP" };
        var currency = new HCMv3.GeneralMasterInfo.Currency { TenantId = tenantId, Code = "KWD", NameEn = "KWD", NameAr = "KWD" };
        Context.PayrollPeriods.Add(period);
        Context.Currencies.Add(currency);
        Context.SaveChanges();

        PayrollArea Area(string code, string name) => new()
        {
            TenantId = tenantId, Code = code, Name = name, PayrollPeriodId = period.Id, CurrencyId = currency.Id
        };
        var inArea = Area("PA-IN", "Kuwait");
        var outArea = Area("PA-OUT", "Dubai");
        Context.PayrollAreas.AddRange(inArea, outArea);
        Context.SaveChanges();

        var reasonTypeId = CreatePayrollReasonType("SR_PA");
        var insideId = CreateEmployee();
        var outsideId = CreateEmployee();
        foreach (var (employeeId, area) in new[] { (insideId, inArea), (outsideId, outArea) })
        {
            Context.EmployeeOrgAssignments.Add(new EmployeeOrgAssignment
            {
                TenantId = tenantId,
                EmployeeId = employeeId,
                StartDate = new DateTime(2020, 1, 1),
                EndDate = new DateTime(9999, 12, 31),
                PayrollAreaId = area.Id
            });
            CreateSalaryRegister(employeeId, reasonTypeId, locked: false);
        }
        Context.SaveChanges();

        var service = CreateAppService();
        service.EmployeeOrgAssignmentRepository = FakeRepository.For<EmployeeOrgAssignment>(Context);

        var result = await service.GetAll(new GetAllSalaryRegistersInput { PayrollAreaId = inArea.Id });

        result.TotalCount.ShouldBe(1);
        result.Items[0].EmployeeId.ShouldBe(insideId);
        result.Items[0].PayrollAreaName.ShouldBe("Kuwait");
    }

    [Fact]
    public async Task Should_Throw_When_Updating_Register_That_Remains_Locked()
    {
        var employeeId = CreateEmployee();
        var reasonTypeId = CreatePayrollReasonType("SR_RT2");
        var registerId = CreateSalaryRegister(employeeId, reasonTypeId, locked: true);
        var service = CreateAppService();

        await Should.ThrowAsync<UserFriendlyException>(async () =>
            await service.CreateOrEdit(new CreateOrEditSalaryRegisterDto
            {
                Id = registerId,
                EmployeeId = employeeId,
                ForPeriod = new DateTime(2026, 1, 1),
                InPeriod = new DateTime(2026, 1, 1),
                PayrollReasonTypeId = reasonTypeId,
                Locked = true
            }));
    }

    [Fact]
    public async Task Should_Allow_Unlocking_A_Locked_Register()
    {
        var employeeId = CreateEmployee();
        var reasonTypeId = CreatePayrollReasonType("SR_RT3");
        var registerId = CreateSalaryRegister(employeeId, reasonTypeId, locked: true);
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditSalaryRegisterDto
        {
            Id = registerId,
            EmployeeId = employeeId,
            ForPeriod = new DateTime(2026, 1, 1),
            InPeriod = new DateTime(2026, 1, 1),
            PayrollReasonTypeId = reasonTypeId,
            Locked = false
        });

        var result = await service.GetAll(new GetAllSalaryRegistersInput { EmployeeId = employeeId });
        result.Items[0].Locked.ShouldBeFalse();
    }

    /// <summary>
    /// REGRESSION (defect: SalaryRegister.PayrollReasonTypeId was ported as a NOT NULL FK). Legacy leaves it
    /// NULL on 62,400 of 64,999 production registers because a REGULAR run never resolves a reason -- only an
    /// off-cycle run does. With the non-nullable port, the engine could not persist a regular register at all:
    /// SaveChanges failed on FK_SalaryRegisters_PayrollReasonTypes_PayrollReasonTypeId (Id 0 does not exist).
    /// The test DbContext is SQLite with FK enforcement on, so this insert genuinely exercises the constraint.
    /// </summary>
    [Fact]
    public async Task Should_Persist_Regular_Register_With_No_PayrollReasonType()
    {
        var employeeId = CreateEmployee();
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditSalaryRegisterDto
        {
            EmployeeId = employeeId,
            ForPeriod = new DateTime(2026, 1, 1),
            InPeriod = new DateTime(2026, 1, 1),
            PayrollRunType = PayrollRunType.Regular,
            PayrollResultType = PayrollResultType.Current,
            PayrollReasonTypeId = null,
            Locked = false
        });

        var result = await service.GetAll(new GetAllSalaryRegistersInput { EmployeeId = employeeId });

        result.TotalCount.ShouldBe(1);
        result.Items[0].PayrollReasonTypeId.ShouldBeNull();
        result.Items[0].PayrollReasonTypeName.ShouldBeNull();

        // And the row really is on disk with a NULL FK -- no '(none)' sentinel row is required.
        var persisted = Context.SalaryRegisters.Single(r => r.EmployeeId == employeeId);
        persisted.PayrollReasonTypeId.ShouldBeNull();
    }

    [Fact]
    public async Task Should_Throw_When_Deleting_Locked_Register()
    {
        var employeeId = CreateEmployee();
        var reasonTypeId = CreatePayrollReasonType("SR_RT4");
        var registerId = CreateSalaryRegister(employeeId, reasonTypeId, locked: true);
        var service = CreateAppService();

        await Should.ThrowAsync<UserFriendlyException>(async () =>
            await service.Delete(new Abp.Application.Services.Dto.EntityDto(registerId)));
    }

    #region << Delete: AdvanceLeavePaid reset (legacy uscSalaryRegisterDelete.ascx.cs 831-878) >>

    private static readonly DateTime OffCyclePaymentDate = new DateTime(2026, 1, 20);

    private int CreateOffCycleRegister(int employeeId, string reasonNameEn)
    {
        var registerId = CreateSalaryRegister(employeeId, CreatePayrollReasonType(reasonNameEn), locked: false);
        var register = Context.SalaryRegisters.Find(registerId);
        register.PayrollRunType = PayrollRunType.OffCycle;
        register.OffCyclePaymentDate = OffCyclePaymentDate;
        Context.SaveChanges();
        return registerId;
    }

    private static EmployeeAbsence AdvancePaidLeave(int employeeId)
    {
        return new EmployeeAbsence
        {
            Id = 1,
            TenantId = 1,
            EmployeeId = employeeId,
            LeavePaymentType = LeavePaymentType.PayInAdvance,
            PaymentDate = OffCyclePaymentDate,
            AdvanceLeavePaid = true
        };
    }

    [Fact]
    public async Task Should_Reset_AdvanceLeavePaid_When_Deleting_An_Advance_Leave_OffCycle_Register()
    {
        var employeeId = CreateEmployee();
        var registerId = CreateOffCycleRegister(employeeId, HCMv3.PayrollManagement.Services.PayrollOffCycleReasons.AdvanceLeave);
        var leave = AdvancePaidLeave(employeeId);

        var service = CreateAppService();
        service.EmployeeAbsenceRepository = PayrollEngineFakes.Repo(leave);

        await service.Delete(new Abp.Application.Services.Dto.EntityDto(registerId));

        leave.AdvanceLeavePaid.ShouldBeFalse();
    }

    [Fact]
    public async Task Should_Not_Reset_AdvanceLeavePaid_When_Deleting_An_End_Of_Service_Register()
    {
        var employeeId = CreateEmployee();
        var registerId = CreateOffCycleRegister(employeeId, HCMv3.PayrollManagement.Services.PayrollOffCycleReasons.EndOfService);
        var leave = AdvancePaidLeave(employeeId);

        var service = CreateAppService();
        service.EmployeeAbsenceRepository = PayrollEngineFakes.Repo(leave);

        await service.Delete(new Abp.Application.Services.Dto.EntityDto(registerId));

        leave.AdvanceLeavePaid.ShouldBeTrue();
    }

    #endregion

    private int CreateNamedEmployee(string code, string fullNameEn)
    {
        var employeeId = CreateEmployee();
        var employee = Context.Employees.Find(employeeId);
        employee.Code = code;
        employee.FullNameEn = fullNameEn;
        Context.SaveChanges();
        return employeeId;
    }

    /// <summary>
    /// The register's own page shows the employee as code and name and, as legacy did, the payroll area of
    /// the employee's current org assignment.
    /// </summary>
    [Fact]
    public async Task Should_Return_One_Register_With_Employee_Name_And_Current_Payroll_Area()
    {
        var tenantId = AbpSession.TenantId ?? 1;
        var period = new PayrollPeriod { TenantId = tenantId, Code = "SR1-PP", NameEn = "SR1-PP", NameAr = "SR1-PP" };
        var currency = new HCMv3.GeneralMasterInfo.Currency { TenantId = tenantId, Code = "KWD", NameEn = "KWD", NameAr = "KWD" };
        Context.PayrollPeriods.Add(period);
        Context.Currencies.Add(currency);
        Context.SaveChanges();
        var area = new PayrollArea
        {
            TenantId = tenantId, Code = "SR1-PA", Name = "Admin. Office", PayrollPeriodId = period.Id, CurrencyId = currency.Id
        };
        Context.PayrollAreas.Add(area);
        Context.SaveChanges();

        var employeeId = CreateNamedEmployee("5363", "Test Employee");
        Context.EmployeeOrgAssignments.Add(new EmployeeOrgAssignment
        {
            TenantId = tenantId,
            EmployeeId = employeeId,
            StartDate = new DateTime(2020, 1, 1),
            EndDate = new DateTime(9999, 12, 31),
            PayrollAreaId = area.Id
        });
        Context.SaveChanges();
        var registerId = CreateSalaryRegister(employeeId, CreatePayrollReasonType("SR_ONE"), locked: false);

        var service = CreateAppService();
        service.EmployeeOrgAssignmentRepository = FakeRepository.For<EmployeeOrgAssignment>(Context);

        var result = await service.GetSalaryRegister(new Abp.Application.Services.Dto.EntityDto(registerId));

        result.Id.ShouldBe(registerId);
        result.EmployeeCode.ShouldBe("5363");
        result.EmployeeName.ShouldBe("Test Employee");
        result.PayrollReasonTypeName.ShouldBe("SR_ONE");
        result.PayrollAreaName.ShouldBe("Admin. Office");
    }

    [Fact]
    public async Task Should_Throw_When_Getting_A_Register_That_Does_Not_Exist()
    {
        var service = CreateAppService();

        await Should.ThrowAsync<Abp.Domain.Entities.EntityNotFoundException>(async () =>
            await service.GetSalaryRegister(new Abp.Application.Services.Dto.EntityDto(987654)));
    }

    /// <summary>The edit dialog shows the employee as code and name instead of the raw employee id.</summary>
    [Fact]
    public async Task Should_Return_Employee_Code_And_Name_For_Edit()
    {
        var employeeId = CreateNamedEmployee("5364", "Edit Employee");
        var registerId = CreateSalaryRegister(employeeId, CreatePayrollReasonType("SR_EDIT"), locked: false);
        var service = CreateAppService();

        var result = await service.GetSalaryRegisterForEdit(new Abp.Application.Services.Dto.EntityDto(registerId));

        result.SalaryRegister.EmployeeId.ShouldBe(employeeId);
        result.EmployeeCode.ShouldBe("5364");
        result.EmployeeName.ShouldBe("Edit Employee");
    }

    /// <summary>The list's search box matches the employee code, the employee name or the reason type.</summary>
    [Theory]
    [InlineData("7101")]
    [InlineData("Searchable")]
    [InlineData("SR_FIND")]
    public async Task Should_Filter_List_By_Employee_Code_Name_Or_Reason_Type(string filter)
    {
        var matchId = CreateNamedEmployee("7101", "Searchable Person");
        var otherId = CreateNamedEmployee("7102", "Other Person");
        CreateSalaryRegister(matchId, CreatePayrollReasonType("SR_FIND"), locked: false);
        CreateSalaryRegister(otherId, CreatePayrollReasonType("SR_SKIP"), locked: false);
        var service = CreateAppService();

        var result = await service.GetAll(new GetAllSalaryRegistersInput { Filter = $"  {filter} " });

        result.TotalCount.ShouldBe(1);
        result.Items[0].EmployeeId.ShouldBe(matchId);
    }

    [Fact]
    public async Task Should_List_All_Registers_When_Filter_Is_Blank()
    {
        var employeeId = CreateNamedEmployee("7103", "Blank Filter");
        CreateSalaryRegister(employeeId, CreatePayrollReasonType("SR_BLANK"), locked: false);
        CreateSalaryRegister(employeeId, CreatePayrollReasonType("SR_BLANK2"), locked: false);
        var service = CreateAppService();

        var result = await service.GetAll(new GetAllSalaryRegistersInput { Filter = "   " });

        result.TotalCount.ShouldBe(2);
    }

    /// <summary>The list's column headers send these sort names (grid field names, camel case).</summary>
    [Theory]
    [InlineData("employee.code ASC", "7201", "7202")]
    [InlineData("employee.code DESC", "7202", "7201")]
    [InlineData("payrollReasonType.nameEn ASC", "7202", "7201")]
    [InlineData("payrollReasonType.nameEn DESC", "7201", "7202")]
    public async Task Should_Sort_List_By_The_Column_Headers_Fields(string sorting, string firstCode, string secondCode)
    {
        var first = CreateNamedEmployee("7201", "Sort One");
        var second = CreateNamedEmployee("7202", "Sort Two");
        CreateSalaryRegister(first, CreatePayrollReasonType("SR_SORT_Z"), locked: false);
        CreateSalaryRegister(second, CreatePayrollReasonType("SR_SORT_A"), locked: false);
        var service = CreateAppService();

        var result = await service.GetAll(new GetAllSalaryRegistersInput { Filter = "Sort ", Sorting = sorting });

        result.Items.Select(i => i.EmployeeCode).ToList().ShouldBe(new[] { firstCode, secondCode });
    }

    [Theory]
    [InlineData("forPeriod DESC")]
    [InlineData("inPeriod ASC")]
    [InlineData("payrollRunType ASC")]
    [InlineData("payrollResultType DESC")]
    [InlineData("offCyclePaymentDate DESC")]
    [InlineData("locked DESC")]
    public async Task Should_Accept_Every_Sortable_Column(string sorting)
    {
        var employeeId = CreateNamedEmployee("7203", "Sort Column");
        CreateSalaryRegister(employeeId, CreatePayrollReasonType("SR_SORT_COL"), locked: true);
        var service = CreateAppService();

        var result = await service.GetAll(new GetAllSalaryRegistersInput { Filter = "7203", Sorting = sorting });

        result.TotalCount.ShouldBe(1);
    }
}
