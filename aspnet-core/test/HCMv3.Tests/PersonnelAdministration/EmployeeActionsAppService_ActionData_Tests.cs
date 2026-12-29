using System;
using System.Linq;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using HCMv3.GeneralMasterInfo;
using HCMv3.PersonnelAdministration;
using HCMv3.PersonnelAdministration.Dto;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.PersonnelAdministration;

/// <summary>
/// The legacy "Action Data" of an Employee Action: the records its personal action asks for, the link from each
/// record back to the action, and their deletion with the action.
/// </summary>
// ReSharper disable once InconsistentNaming
public class EmployeeActionsAppService_ActionData_Tests : AppTestBase
{
    private readonly IEmployeeActionsAppService _appService;
    private readonly IEmployeeManagersAppService _managersAppService;

    public EmployeeActionsAppService_ActionData_Tests()
    {
        LoginAsDefaultTenantAdmin();
        _appService = Resolve<IEmployeeActionsAppService>();
        _managersAppService = Resolve<IEmployeeManagersAppService>();
    }

    private Employee CreateTestEmployee(string code)
    {
        Nationality nationality = null;
        Employee employee = null;
        UsingDbContext(context =>
        {
            nationality = context.Nationalities.Add(new Nationality
            {
                TenantId = AbpSession.TenantId ?? 1,
                Code = Guid.NewGuid().ToString("N").Substring(0, 8),
                NameEn = "N",
                NameAr = "N"
            }).Entity;
        });

        UsingDbContext(context =>
        {
            employee = context.Set<Employee>().Add(new Employee
            {
                TenantId = AbpSession.TenantId ?? 1,
                Code = code,
                FirstNameEn = "F",
                LastNameEn = "L",
                FirstNameAr = "ف",
                LastNameAr = "ل",
                FullNameEn = "F L",
                FullNameAr = "ف ل",
                BirthDate = new DateTime(1990, 1, 1),
                JoiningDate = new DateTime(2020, 1, 1),
                ProbationEndDate = new DateTime(2020, 4, 1),
                NationalityId = nationality.Id
            }).Entity;
        });
        return employee;
    }

    private async Task<int> CreateActionAsync(int employeeId, string code, Action<PersonalAction> configure)
    {
        PersonalAction personalAction = null;
        PersonalActionReason reason = null;
        UsingDbContext(context =>
        {
            var entity = new PersonalAction
            {
                TenantId = AbpSession.TenantId ?? 1,
                Code = code,
                NameEn = code,
                NameAr = code
            };
            configure(entity);
            personalAction = context.Set<PersonalAction>().Add(entity).Entity;
        });
        UsingDbContext(context =>
        {
            reason = context.Set<PersonalActionReason>().Add(new PersonalActionReason
            {
                TenantId = AbpSession.TenantId ?? 1,
                Code = code + "R",
                NameEn = code + "R",
                NameAr = code + "R",
                PersonalActionId = personalAction.Id
            }).Entity;
        });

        var saved = await _appService.CreateOrEdit(new CreateOrEditEmployeeActionDto
        {
            EmployeeId = employeeId,
            PersonalActionId = personalAction.Id,
            ActionReasonId = reason.Id,
            StartDate = new DateTime(2021, 3, 1)
        });
        return saved.Id;
    }

    private int InsertBasicPay(int employeeId, int actionId)
    {
        var id = 0;
        UsingDbContext(context =>
        {
            var entity = context.Set<EmployeeBasicPay>().Add(new EmployeeBasicPay
            {
                TenantId = AbpSession.TenantId ?? 1,
                EmployeeId = employeeId,
                StartDate = new DateTime(2021, 3, 1),
                EndDate = new DateTime(9999, 12, 31),
                EmployeeActionId = actionId
            }).Entity;
            context.SaveChanges();
            id = entity.Id;
        });
        return id;
    }

    [Fact]
    public async Task Should_Return_Id_Of_Saved_Action_And_Not_Pending_When_Not_Routed()
    {
        //Arrange
        var employee = CreateTestEmployee("AD100");

        //Act
        var actionId = await CreateActionAsync(employee.Id, "ADPA100", _ => { });

        //Assert
        actionId.ShouldBeGreaterThan(0);
        var edit = await _appService.GetEmployeeActionForEdit(new EntityDto(actionId));
        edit.EmployeeAction.EmployeeId.ShouldBe(employee.Id);

        var again = await _appService.CreateOrEdit(edit.EmployeeAction);
        again.Id.ShouldBe(actionId);
        again.IsPendingApproval.ShouldBeFalse();
    }

    [Fact]
    public async Task Should_Report_Required_Flags_Of_The_Personal_Action()
    {
        //Arrange
        var employee = CreateTestEmployee("AD200");
        var actionId = await CreateActionAsync(employee.Id, "ADPA200", a =>
        {
            a.ReqManager = true;
            a.ReqFnFPayment = true;
        });

        //Act
        var data = await _appService.GetEmployeeActionData(new EntityDto(actionId));

        //Assert
        data.EmployeeActionId.ShouldBe(actionId);
        data.EmployeeId.ShouldBe(employee.Id);
        data.StartDate.ShouldBe(new DateTime(2021, 3, 1));
        data.ReqManager.ShouldBeTrue();
        data.ReqFnFPayment.ShouldBeTrue();
        data.ReqOrgAssignment.ShouldBeFalse();
        data.ReqBasicPay.ShouldBeFalse();
        data.ReqContract.ShouldBeFalse();
        data.ReqOnHold.ShouldBeFalse();
        data.ReqSeparation.ShouldBeFalse();
        data.ManagerId.ShouldBeNull();
        data.BasicPayId.ShouldBeNull();
    }

    [Fact]
    public async Task Should_Report_Records_Entered_From_The_Action()
    {
        //Arrange
        var employee = CreateTestEmployee("AD300");
        var manager = CreateTestEmployee("AD301");
        var actionId = await CreateActionAsync(employee.Id, "ADPA300", a => a.ReqManager = true);

        await _managersAppService.CreateOrEdit(new CreateOrEditEmployeeManagerDto
        {
            EmployeeId = employee.Id,
            ManagerId = manager.Id,
            StartDate = new DateTime(2021, 3, 1),
            EmployeeActionId = actionId
        });
        var basicPayId = InsertBasicPay(employee.Id, actionId);

        //Act
        var data = await _appService.GetEmployeeActionData(new EntityDto(actionId));

        //Assert
        var managerId = UsingDbContext(context => context.Set<EmployeeManager>().Single(m => m.EmployeeId == employee.Id).Id);
        data.ManagerId.ShouldBe(managerId);
        data.BasicPayId.ShouldBe(basicPayId);
        data.OrgAssignmentId.ShouldBeNull();
        data.ContractId.ShouldBeNull();
        data.OnHoldId.ShouldBeNull();
        data.SeparationId.ShouldBeNull();
        data.FnFPaymentId.ShouldBeNull();
    }

    [Fact]
    public async Task Should_Keep_Action_Link_When_Manager_Is_Edited_Without_It()
    {
        //Arrange
        var employee = CreateTestEmployee("AD400");
        var manager = CreateTestEmployee("AD401");
        var otherManager = CreateTestEmployee("AD402");
        var actionId = await CreateActionAsync(employee.Id, "ADPA400", a => a.ReqManager = true);
        await _managersAppService.CreateOrEdit(new CreateOrEditEmployeeManagerDto
        {
            EmployeeId = employee.Id,
            ManagerId = manager.Id,
            StartDate = new DateTime(2021, 3, 1),
            EmployeeActionId = actionId
        });
        var managerRowId = UsingDbContext(context => context.Set<EmployeeManager>().Single(m => m.EmployeeId == employee.Id).Id);

        //Act
        var forEdit = await _managersAppService.GetEmployeeManagerForEdit(new EntityDto(managerRowId));
        forEdit.EmployeeManager.EmployeeActionId.ShouldBe(actionId);

        await _managersAppService.CreateOrEdit(new CreateOrEditEmployeeManagerDto
        {
            Id = managerRowId,
            EmployeeId = employee.Id,
            ManagerId = otherManager.Id,
            StartDate = new DateTime(2021, 3, 1)
        });

        //Assert
        var stored = UsingDbContext(context => context.Set<EmployeeManager>().Single(m => m.Id == managerRowId));
        stored.ManagerId.ShouldBe(otherManager.Id);
        stored.EmployeeActionId.ShouldBe(actionId);
    }

    [Fact]
    public async Task Should_Delete_Records_Entered_From_The_Action_With_It()
    {
        //Arrange
        var employee = CreateTestEmployee("AD500");
        var manager = CreateTestEmployee("AD501");
        var actionId = await CreateActionAsync(employee.Id, "ADPA500", a => a.ReqManager = true);
        await _managersAppService.CreateOrEdit(new CreateOrEditEmployeeManagerDto
        {
            EmployeeId = employee.Id,
            ManagerId = manager.Id,
            StartDate = new DateTime(2021, 3, 1),
            EmployeeActionId = actionId
        });
        InsertBasicPay(employee.Id, actionId);

        //Act
        await _appService.Delete(new EntityDto(actionId));

        //Assert
        UsingDbContext(context =>
        {
            context.Set<EmployeeAction>().Any(a => a.Id == actionId && !a.IsDeleted).ShouldBeFalse();
            context.Set<EmployeeManager>().Any(m => m.EmployeeId == employee.Id && !m.IsDeleted).ShouldBeFalse();
            context.Set<EmployeeBasicPay>().Any(b => b.EmployeeId == employee.Id && !b.IsDeleted).ShouldBeFalse();
        });
    }

    [Fact]
    public async Task Should_Leave_Records_Of_Other_Actions_When_An_Action_Is_Deleted()
    {
        //Arrange
        var employee = CreateTestEmployee("AD600");
        var manager = CreateTestEmployee("AD601");
        var actionId = await CreateActionAsync(employee.Id, "ADPA600", a => a.ReqManager = true);
        await _managersAppService.CreateOrEdit(new CreateOrEditEmployeeManagerDto
        {
            EmployeeId = employee.Id,
            ManagerId = manager.Id,
            StartDate = new DateTime(2020, 6, 1)
        });

        //Act
        await _appService.Delete(new EntityDto(actionId));

        //Assert
        UsingDbContext(context =>
            context.Set<EmployeeManager>().Count(m => m.EmployeeId == employee.Id && !m.IsDeleted).ShouldBe(1));
    }
}
