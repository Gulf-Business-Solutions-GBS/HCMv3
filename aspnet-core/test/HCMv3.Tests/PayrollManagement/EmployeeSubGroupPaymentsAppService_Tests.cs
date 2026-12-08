using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.UI;
using HCMv3.PayrollManagement;
using HCMv3.PayrollManagement.Dto;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.PayrollManagement;

// ReSharper disable once InconsistentNaming
public class EmployeeSubGroupPaymentsAppService_Tests : PayrollManagementAppServiceTestBase
{
    private EmployeeSubGroupPaymentsAppService CreateAppService()
    {
        return CreateService(() => new EmployeeSubGroupPaymentsAppService(FakeRepository.For<EmployeeSubGroupPayment>(Context), FakeRepository.For<WageType>(Context)));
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

    private int CreateWageType(string code, bool includeInBasicPay, bool includeInCalculatedPay)
    {
        var wageType = new WageType
        {
            TenantId = AbpSession.TenantId ?? 1,
            Code = code,
            NameEn = "WT " + code,
            NameAr = "WT " + code,
            ShortNameEn = code,
            ShortNameAr = code,
            Status = true,
            PayrollOrder = 1,
            IncludeInBasicPay = includeInBasicPay,
            IncludeInCalculatedPay = includeInCalculatedPay
        };
        Context.WageTypes.Add(wageType);
        Context.SaveChanges();
        return wageType.Id;
    }

    [Fact]
    public async Task Should_Create_EmployeeSubGroupPayment_With_WageType_Name()
    {
        var subGroupId = CreateEmployeeSubGroup("ESG1");
        var wageTypeId = CreateWageType("1001", includeInBasicPay: true, includeInCalculatedPay: false);
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditEmployeeSubGroupPaymentDto
        {
            EmployeeSubGroupId = subGroupId,
            WageTypeId = wageTypeId,
            Amount = 500,
            PayInterval = PayInterval.Monthly,
            PayMonth = CustomStartMonth.January
        });

        var result = await service.GetAll(new GetAllEmployeeSubGroupPaymentsInput());
        result.TotalCount.ShouldBe(1);
        result.Items[0].Amount.ShouldBe(500);
        result.Items[0].WageTypeName.ShouldBe("WT 1001");
    }

    [Fact]
    public async Task Should_Update_EmployeeSubGroupPayment()
    {
        var subGroupId = CreateEmployeeSubGroup("ESG2");
        var basicWageTypeId = CreateWageType("1002", includeInBasicPay: true, includeInCalculatedPay: false);
        var calculatedWageTypeId = CreateWageType("1003", includeInBasicPay: false, includeInCalculatedPay: true);
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditEmployeeSubGroupPaymentDto
        {
            EmployeeSubGroupId = subGroupId,
            WageTypeId = basicWageTypeId,
            Amount = 100,
            PayInterval = PayInterval.Monthly
        });

        var created = await service.GetAll(new GetAllEmployeeSubGroupPaymentsInput());
        var id = created.Items[0].Id;

        await service.CreateOrEdit(new CreateOrEditEmployeeSubGroupPaymentDto
        {
            Id = id,
            EmployeeSubGroupId = subGroupId,
            WageTypeId = calculatedWageTypeId,
            Amount = 999,
            PayInterval = PayInterval.Yearly
        });

        var updated = await service.GetEmployeeSubGroupPaymentForEdit(new EntityDto(id));
        updated.EmployeeSubGroupPayment.Amount.ShouldBe(999);
        updated.EmployeeSubGroupPayment.PayInterval.ShouldBe(PayInterval.Yearly);
    }

    [Fact]
    public async Task Should_Throw_When_WageType_Missing()
    {
        var subGroupId = CreateEmployeeSubGroup("ESG3");
        var service = CreateAppService();

        await Should.ThrowAsync<UserFriendlyException>(() => service.CreateOrEdit(new CreateOrEditEmployeeSubGroupPaymentDto
        {
            EmployeeSubGroupId = subGroupId,
            Amount = 100,
            PayInterval = PayInterval.Monthly
        }));
    }

    [Fact]
    public async Task Should_Throw_When_Amount_Is_Zero()
    {
        var subGroupId = CreateEmployeeSubGroup("ESG4");
        var wageTypeId = CreateWageType("1004", includeInBasicPay: true, includeInCalculatedPay: false);
        var service = CreateAppService();

        await Should.ThrowAsync<UserFriendlyException>(() => service.CreateOrEdit(new CreateOrEditEmployeeSubGroupPaymentDto
        {
            EmployeeSubGroupId = subGroupId,
            WageTypeId = wageTypeId,
            Amount = 0,
            PayInterval = PayInterval.Monthly
        }));
    }

    [Fact]
    public async Task Should_Throw_On_Duplicate_WageType_In_Same_Grade()
    {
        var subGroupId = CreateEmployeeSubGroup("ESG5");
        var wageTypeId = CreateWageType("1005", includeInBasicPay: true, includeInCalculatedPay: false);
        var service = CreateAppService();
        var input = new CreateOrEditEmployeeSubGroupPaymentDto
        {
            EmployeeSubGroupId = subGroupId,
            WageTypeId = wageTypeId,
            Amount = 100,
            PayInterval = PayInterval.Monthly
        };

        await service.CreateOrEdit(input);

        await Should.ThrowAsync<UserFriendlyException>(() => service.CreateOrEdit(new CreateOrEditEmployeeSubGroupPaymentDto
        {
            EmployeeSubGroupId = subGroupId,
            WageTypeId = wageTypeId,
            Amount = 200,
            PayInterval = PayInterval.Monthly
        }));
    }

    [Theory]
    [InlineData(PayInterval.EndOfService)]
    [InlineData(PayInterval.Yearly)]
    public async Task Should_Throw_When_EndOfService_Or_Yearly_WageType_Not_IncludeInCalculatedPay(PayInterval payInterval)
    {
        var subGroupId = CreateEmployeeSubGroup("ESG6" + (int)payInterval);
        var wageTypeId = CreateWageType("1006" + (int)payInterval, includeInBasicPay: true, includeInCalculatedPay: false);
        var service = CreateAppService();

        await Should.ThrowAsync<UserFriendlyException>(() => service.CreateOrEdit(new CreateOrEditEmployeeSubGroupPaymentDto
        {
            EmployeeSubGroupId = subGroupId,
            WageTypeId = wageTypeId,
            Amount = 100,
            PayInterval = payInterval
        }));
    }

    [Theory]
    [InlineData(PayInterval.Monthly)]
    [InlineData(PayInterval.Daily)]
    [InlineData(PayInterval.Hourly)]
    public async Task Should_Throw_When_Regular_Interval_WageType_Not_IncludeInBasicPay(PayInterval payInterval)
    {
        var subGroupId = CreateEmployeeSubGroup("ESG7" + (int)payInterval);
        var wageTypeId = CreateWageType("1007" + (int)payInterval, includeInBasicPay: false, includeInCalculatedPay: true);
        var service = CreateAppService();

        await Should.ThrowAsync<UserFriendlyException>(() => service.CreateOrEdit(new CreateOrEditEmployeeSubGroupPaymentDto
        {
            EmployeeSubGroupId = subGroupId,
            WageTypeId = wageTypeId,
            Amount = 100,
            PayInterval = payInterval
        }));
    }

    [Fact]
    public async Task Should_Allow_EndOfService_With_IncludeInCalculatedPay_WageType()
    {
        var subGroupId = CreateEmployeeSubGroup("ESG8");
        var wageTypeId = CreateWageType("1008", includeInBasicPay: false, includeInCalculatedPay: true);
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditEmployeeSubGroupPaymentDto
        {
            EmployeeSubGroupId = subGroupId,
            WageTypeId = wageTypeId,
            Amount = 100,
            PayInterval = PayInterval.EndOfService
        });

        (await service.GetAll(new GetAllEmployeeSubGroupPaymentsInput())).TotalCount.ShouldBe(1);
    }
}
