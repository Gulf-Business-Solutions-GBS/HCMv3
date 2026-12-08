using System.Linq;
using System;
using System.Threading.Tasks;
using Abp.UI;
using HCMv3.PayrollManagement;
using HCMv3.PayrollManagement.Dto;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.PayrollManagement;

// ReSharper disable once InconsistentNaming
public class EmployeeSubGroupTicketsAppService_Tests : PayrollManagementAppServiceTestBase
{
    private EmployeeSubGroupTicketsAppService CreateAppService()
    {
        return CreateService(() => new EmployeeSubGroupTicketsAppService(FakeRepository.For<EmployeeSubGroupTicket>(Context), FakeRepository.For<TicketType>(Context)));
    }

    private int CreateEmployeeSubGroup(string code)
    {
        var group = new EmployeeGroup { TenantId = AbpSession.TenantId ?? 1, Code = code, NameEn = code, NameAr = code };
        Context.EmployeeGroups.Add(group);
        Context.SaveChanges();

        var subGroup = new EmployeeSubGroup { TenantId = AbpSession.TenantId ?? 1, EmployeeGroupId = group.Id, Code = code, NameEn = code, NameAr = code };
        Context.EmployeeSubGroups.Add(subGroup);
        Context.SaveChanges();
        return subGroup.Id;
    }

    [Fact]
    public async Task Should_Create_EmployeeSubGroupTicket()
    {
        var subGroupId = CreateEmployeeSubGroup("ESG1");
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditEmployeeSubGroupTicketDto
        {
            EmployeeSubGroupId = subGroupId,
            TicketTypeId = 100,
            StartDate = new DateTime(2020, 1, 1),
            EndDate = new DateTime(2020, 12, 31),
            TicketCount = 1,
            FareType = FareType.Return,
            AccrualPeriod = AccrualPeriod.CalendarYear
        });

        var result = await service.GetAll(new GetAllEmployeeSubGroupTicketsInput());
        result.TotalCount.ShouldBe(1);
    }

    [Fact]
    public async Task Should_Throw_On_Overlap()
    {
        var subGroupId = CreateEmployeeSubGroup("ESG2");
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditEmployeeSubGroupTicketDto
        {
            EmployeeSubGroupId = subGroupId,
            TicketTypeId = 200,
            StartDate = new DateTime(2020, 1, 1),
            EndDate = new DateTime(2020, 12, 31)
        });

        await Should.ThrowAsync<UserFriendlyException>(async () =>
            await service.CreateOrEdit(new CreateOrEditEmployeeSubGroupTicketDto
            {
                EmployeeSubGroupId = subGroupId,
                TicketTypeId = 200,
                StartDate = new DateTime(2020, 6, 1),
                EndDate = new DateTime(2021, 6, 1)
            }));
    }

    [Fact]
    public async Task Should_Throw_When_TicketType_Missing()
    {
        var grade = AddGrade("TKREQ");

        await Should.ThrowAsync<UserFriendlyException>(() => CreateAppService().CreateOrEdit(new CreateOrEditEmployeeSubGroupTicketDto
        {
            EmployeeSubGroupId = grade.Id,
            StartDate = new DateTime(2026, 1, 1),
            EndDate = new DateTime(2026, 12, 31)
        }));
    }

    [Fact]
    public async Task Should_Return_TicketType_Name_In_List()
    {
        var grade = AddGrade("TKNAM");
        var ticketType = new TicketType { TenantId = grade.TenantId, Code = "ANN", NameEn = "Annual Ticket", NameAr = "Annual Ticket" };
        Context.TicketTypes.Add(ticketType);
        Context.SaveChanges();
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditEmployeeSubGroupTicketDto
        {
            EmployeeSubGroupId = grade.Id,
            TicketTypeId = ticketType.Id,
            StartDate = new DateTime(2026, 1, 1),
            EndDate = new DateTime(2026, 12, 31)
        });

        var result = await service.GetAll(new GetAllEmployeeSubGroupTicketsInput { EmployeeSubGroupId = grade.Id });
        result.Items.Single().TicketTypeName.ShouldBe("Annual Ticket");
    }
}
