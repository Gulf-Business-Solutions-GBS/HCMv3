using System;
using System.Linq;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Domain.Uow;
using Abp.UI;
using HCMv3.TimeManagement.Services;
using NSubstitute;
using HCMv3.PersonnelAdministration;
using HCMv3.TimeManagement;
using HCMv3.TimeManagement.Dto;
using HCMv3.Tests.PerformanceManagement;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.TimeManagement;

// ReSharper disable once InconsistentNaming
public class EmployeeSubstituteDutiesAppService_Tests : TimeManagementAppServiceTestBase
{
    /// <summary>
    /// The submitter is faked here: this harness runs against a private Sqlite context with no workflow
    /// catalog and no approval engine, so the fake reproduces the only part these tests care about -- the
    /// row is inserted, with a null WorkflowStatus, which is exactly what the real submitter does when the
    /// type is not workflow-enabled. The routing itself is covered end to end against the real engine in
    /// <c>HCMv3.Tests.Workflow.SubstituteDutyWorkflow_Tests</c>.
    /// </summary>
    private readonly ISubstituteDutyLeaveRecalculator _leaveRecalculator = Substitute.For<ISubstituteDutyLeaveRecalculator>();

    private EmployeeSubstituteDutiesAppService CreateAppService()
    {
        var service = CreateService(() => new EmployeeSubstituteDutiesAppService(
            FakeRepository.For<EmployeeSubstituteDuty>(Context),
            new FakeAdminTransactionSubmitter(),
            _leaveRecalculator));

        // Edit and delete switch the ApprovedOnly filter off on the current unit of work; a stand-in is
        // enough, since the fake repository saves on every call.
        service.UnitOfWorkManager = Substitute.For<IUnitOfWorkManager>();
        return service;
    }

    private int CreateNationality()
    {
        var entity = new HCMv3.GeneralMasterInfo.Nationality
        {
            TenantId = AbpSession.TenantId ?? 1,
            NameEn = "Local",
            NameAr = "محلي"
        };
        Context.Nationalities.Add(entity);
        Context.SaveChanges();
        return entity.Id;
    }

    private int CreateEmployee(string firstName)
    {
        var entity = new Employee
        {
            TenantId = AbpSession.TenantId ?? 1,
            FirstNameEn = firstName,
            LastNameEn = "Doe",
            FirstNameAr = firstName,
            LastNameAr = "Doe",
            FullNameEn = firstName,
            FullNameAr = firstName,
            NationalityId = CreateNationality()
        };
        Context.Employees.Add(entity);
        Context.SaveChanges();
        return entity.Id;
    }

    private int CreateDuty(string code)
    {
        var entity = new Duty
        {
            TenantId = AbpSession.TenantId ?? 1,
            Code = code,
            NameEn = code,
            NameAr = code
        };
        Context.Duties.Add(entity);
        Context.SaveChanges();
        return entity.Id;
    }

    [Fact]
    public async Task Should_Create_EmployeeSubstituteDuty()
    {
        var employeeId = CreateEmployee("John");
        var dutyId = CreateDuty("D1");
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditEmployeeSubstituteDutyDto
        {
            EmployeeId = employeeId,
            DutyId = dutyId,
            SubstituteDate = new DateTime(2026, 1, 1)
        });

        var result = await service.GetAll(new GetAllEmployeeSubstituteDutiesInput());
        result.TotalCount.ShouldBe(1);
        result.Items[0].EmployeeId.ShouldBe(employeeId);
        result.Items[0].DutyId.ShouldBe(dutyId);
    }

    [Fact]
    public async Task Should_Throw_On_Duplicate_SubstituteDate_For_Same_Employee()
    {
        var employeeId = CreateEmployee("Jane");
        var dutyId = CreateDuty("D2");
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditEmployeeSubstituteDutyDto
        {
            EmployeeId = employeeId,
            DutyId = dutyId,
            SubstituteDate = new DateTime(2026, 1, 1)
        });

        await Should.ThrowAsync<UserFriendlyException>(async () =>
            await service.CreateOrEdit(new CreateOrEditEmployeeSubstituteDutyDto
            {
                EmployeeId = employeeId,
                DutyId = dutyId,
                SubstituteDate = new DateTime(2026, 1, 1)
            }));
    }

    [Fact]
    public async Task Should_Recalculate_Leaves_On_The_Substitute_Date_When_Created()
    {
        var employeeId = CreateEmployee("Rec");
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditEmployeeSubstituteDutyDto
        {
            EmployeeId = employeeId,
            DutyId = CreateDuty("D3"),
            SubstituteDate = new DateTime(2026, 2, 5, 10, 30, 0)
        });

        await _leaveRecalculator.Received(1).RecalculateAsync(
            employeeId, Arg.Is<DateTime[]>(d => d.Length == 1 && d[0] == new DateTime(2026, 2, 5)));
    }

    [Fact]
    public async Task Should_Recalculate_Leaves_On_Both_Dates_When_The_Date_Is_Moved()
    {
        var employeeId = CreateEmployee("Move");
        var service = CreateAppService();
        await service.CreateOrEdit(new CreateOrEditEmployeeSubstituteDutyDto
        {
            EmployeeId = employeeId,
            DutyId = CreateDuty("D4"),
            SubstituteDate = new DateTime(2026, 2, 5)
        });
        _leaveRecalculator.ClearReceivedCalls();

        var edit = (await service.GetEmployeeSubstituteDutyForEdit(new EntityDto(Context.EmployeeSubstituteDuties.Single().Id))).EmployeeSubstituteDuty;
        edit.SubstituteDate = new DateTime(2026, 2, 9);
        await service.CreateOrEdit(edit);

        Context.EmployeeSubstituteDuties.Single().SubstituteDate.ShouldBe(new DateTime(2026, 2, 9));
        await _leaveRecalculator.Received(1).RecalculateAsync(
            employeeId,
            Arg.Is<DateTime[]>(d => d.Length == 2 && d[0] == new DateTime(2026, 2, 5) && d[1] == new DateTime(2026, 2, 9)));
    }

    [Fact]
    public async Task Should_Recalculate_Leaves_When_Deleted()
    {
        var employeeId = CreateEmployee("Del");
        var service = CreateAppService();
        await service.CreateOrEdit(new CreateOrEditEmployeeSubstituteDutyDto
        {
            EmployeeId = employeeId,
            DutyId = CreateDuty("D5"),
            SubstituteDate = new DateTime(2026, 2, 5)
        });
        _leaveRecalculator.ClearReceivedCalls();

        await service.Delete(new EntityDto(Context.EmployeeSubstituteDuties.Single().Id));

        Context.EmployeeSubstituteDuties.Count().ShouldBe(0);
        await _leaveRecalculator.Received(1).RecalculateAsync(
            employeeId, Arg.Is<DateTime[]>(d => d.Length == 1 && d[0] == new DateTime(2026, 2, 5)));
    }

    [Fact]
    public async Task Should_Not_Recalculate_Leaves_For_An_Override_Awaiting_Approval()
    {
        var employeeId = CreateEmployee("Pend");
        var pending = new EmployeeSubstituteDuty
        {
            TenantId = AbpSession.TenantId ?? 1,
            EmployeeId = employeeId,
            DutyId = CreateDuty("D6"),
            SubstituteDate = new DateTime(2026, 2, 5),
            WorkflowStatus = HCMv3.Workflow.RequestStatus.Open
        };
        Context.EmployeeSubstituteDuties.Add(pending);
        Context.SaveChanges();
        var service = CreateAppService();

        await service.Delete(new EntityDto(pending.Id));

        await _leaveRecalculator.DidNotReceiveWithAnyArgs().RecalculateAsync(default);
    }

    [Fact]
    public async Task Should_Filter_All_Employees_List_By_Duty_Name()
    {
        var service = CreateAppService();
        await service.CreateOrEdit(new CreateOrEditEmployeeSubstituteDutyDto
        {
            EmployeeId = CreateEmployee("Alice"), DutyId = CreateDuty("Night"), SubstituteDate = new DateTime(2026, 1, 1)
        });
        await service.CreateOrEdit(new CreateOrEditEmployeeSubstituteDutyDto
        {
            EmployeeId = CreateEmployee("Bob"), DutyId = CreateDuty("Morning"), SubstituteDate = new DateTime(2026, 1, 1)
        });

        var result = await service.GetAll(new GetAllEmployeeSubstituteDutiesInput { Filter = "Nig" });

        result.TotalCount.ShouldBe(1);
        result.Items[0].DutyName.ShouldBe("Night");
    }
}
