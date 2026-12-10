using System;
using System.Linq;
using System.Threading.Tasks;
using Abp.UI;
using HCMv3.TimeManagement;
using HCMv3.TimeManagement.Dto;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.TimeManagement;

// ReSharper disable once InconsistentNaming
public class DutiesAppService_Tests : TimeManagementAppServiceTestBase
{
    private DutiesAppService CreateAppService()
    {
        return CreateService(() => new DutiesAppService(
            FakeRepository.For<Duty>(Context),
            FakeRepository.For<BreakShift>(Context),
            FakeRepository.For<DutyPeriod>(Context),
            FakeRepository.For<DutyPeriodDetail>(Context),
            FakeRepository.For<EmployeeSubstituteDuty>(Context)));
    }

    [Fact]
    public async Task Should_Create_Duty()
    {
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditDutyDto
        {
            Code = "D1",
            NameEn = "Morning Shift",
            NameAr = "وردية الصباح",
            StartDate = new DateTime(2026, 1, 1),
            EndDate = new DateTime(2026, 12, 31),
            StartTime = new TimeSpan(8, 0, 0),
            EndTime = new TimeSpan(16, 0, 0)
        });

        var result = await service.GetAll(new GetAllDutiesInput());
        result.TotalCount.ShouldBe(1);
        result.Items[0].NameEn.ShouldBe("Morning Shift");
    }

    [Fact]
    public async Task Should_Compute_Planned_Minutes()
    {
        var duty = new Duty
        {
            StartTime = new TimeSpan(8, 0, 0),
            EndTime = new TimeSpan(17, 0, 0)
        };

        DutyCalculations.GetPlannedMinutes(duty).ShouldBe(9 * 60);
    }

    [Fact]
    public async Task Should_Return_Zero_Planned_Minutes_For_WeeklyOff()
    {
        var duty = new Duty
        {
            IsWeeklyOff = true,
            StartTime = new TimeSpan(8, 0, 0),
            EndTime = new TimeSpan(17, 0, 0)
        };

        DutyCalculations.GetPlannedMinutes(duty).ShouldBe(0);
    }

    [Fact]
    public async Task Should_Throw_When_Duty_StartTime_After_EndTime()
    {
        var service = CreateAppService();

        await Should.ThrowAsync<UserFriendlyException>(async () =>
            await service.CreateOrEdit(new CreateOrEditDutyDto
            {
                Code = "D2",
                NameEn = "Bad Duty",
                NameAr = "وردية خاطئة",
                StartDate = new DateTime(2026, 1, 1),
                EndDate = new DateTime(2026, 12, 31),
                StartTime = new TimeSpan(17, 0, 0),
                EndTime = new TimeSpan(8, 0, 0)
            }));
    }

    private static CreateOrEditDutyDto NewDuty(string code, bool? isActive = null)
    {
        var dto = new CreateOrEditDutyDto
        {
            Code = code,
            NameEn = "Duty " + code,
            NameAr = "Duty " + code,
            StartDate = new DateTime(2026, 1, 1),
            EndDate = new DateTime(2026, 12, 31),
            StartTime = new TimeSpan(8, 0, 0),
            EndTime = new TimeSpan(16, 0, 0)
        };
        if (isActive.HasValue)
        {
            dto.IsActive = isActive.Value;
        }

        return dto;
    }

    [Fact]
    public void Should_Default_IsActive_To_True_For_A_New_Duty()
    {
        new Duty().IsActive.ShouldBeTrue();
        new CreateOrEditDutyDto().IsActive.ShouldBeTrue();
    }

    [Fact]
    public async Task Should_Save_IsActive_And_Return_It_For_Edit()
    {
        var service = CreateAppService();
        await service.CreateOrEdit(NewDuty("IA1", isActive: false));

        var list = await service.GetAll(new GetAllDutiesInput());
        list.Items.ShouldHaveSingleItem().IsActive.ShouldBeFalse();

        var forEdit = await service.GetDutyForEdit(new Abp.Application.Services.Dto.EntityDto(list.Items[0].Id));
        forEdit.Duty.IsActive.ShouldBeFalse();
    }

    [Fact]
    public async Task Should_List_Every_Duty_When_No_Active_Filter_Is_Sent()
    {
        var service = CreateAppService();
        await service.CreateOrEdit(NewDuty("IA2"));
        await service.CreateOrEdit(NewDuty("IA3", isActive: false));

        var result = await service.GetAll(new GetAllDutiesInput());

        result.TotalCount.ShouldBe(2);
    }

    [Fact]
    public async Task Should_Offer_Only_Active_Duties_When_Filtered()
    {
        var service = CreateAppService();
        await service.CreateOrEdit(NewDuty("IA4"));
        await service.CreateOrEdit(NewDuty("IA5", isActive: false));

        var result = await service.GetAll(new GetAllDutiesInput { IsActive = true });

        result.Items.ShouldHaveSingleItem().Code.ShouldBe("IA4");
    }

    [Fact]
    public async Task Should_Keep_An_Included_Inactive_Duty_In_The_Filtered_List()
    {
        var service = CreateAppService();
        await service.CreateOrEdit(NewDuty("IA6"));
        await service.CreateOrEdit(NewDuty("IA7", isActive: false));
        await service.CreateOrEdit(NewDuty("IA8", isActive: false));
        var all = await service.GetAll(new GetAllDutiesInput());
        var currentId = all.Items.Single(d => d.Code == "IA7").Id;

        var result = await service.GetAll(new GetAllDutiesInput
        {
            IsActive = true,
            IncludeIds = new System.Collections.Generic.List<int> { currentId }
        });

        result.Items.Select(d => d.Code).OrderBy(c => c).ShouldBe(new[] { "IA6", "IA7" });
    }

    [Fact]
    public async Task Should_Accept_A_Night_Shift_That_Ends_The_Next_Day()
    {
        var service = CreateAppService();
        var dto = NewDuty("N1");
        dto.StartTime = new TimeSpan(22, 0, 0);
        dto.EndTime = new TimeSpan(6, 0, 0);
        dto.IsNightShift = true;

        await service.CreateOrEdit(dto);

        Context.Duties.Count(d => d.Code == "N1").ShouldBe(1);
    }

    [Fact]
    public async Task Should_Throw_When_Night_Shift_Lasts_More_Than_24_Hours()
    {
        var service = CreateAppService();
        var dto = NewDuty("N2");
        dto.StartTime = new TimeSpan(8, 0, 0);
        dto.EndTime = new TimeSpan(9, 0, 0);
        dto.IsNightShift = true;

        await Should.ThrowAsync<UserFriendlyException>(async () => await service.CreateOrEdit(dto));
    }

    [Fact]
    public async Task Should_Throw_When_Start_And_End_Time_Are_Equal_On_A_Working_Duty()
    {
        var service = CreateAppService();
        var dto = NewDuty("N3");
        dto.StartTime = new TimeSpan(8, 0, 0);
        dto.EndTime = new TimeSpan(8, 0, 0);

        await Should.ThrowAsync<UserFriendlyException>(async () => await service.CreateOrEdit(dto));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Should_Accept_A_Zero_Length_WeeklyOff_Or_RestDay_Duty(bool isWeeklyOff, bool isRestDay)
    {
        var service = CreateAppService();
        var dto = NewDuty("OFF");
        dto.StartTime = TimeSpan.Zero;
        dto.EndTime = TimeSpan.Zero;
        dto.IsWeeklyOff = isWeeklyOff;
        dto.IsRestDay = isRestDay;

        await service.CreateOrEdit(dto);

        Context.Duties.Count(d => d.Code == "OFF").ShouldBe(1);
    }

    [Fact]
    public async Task Should_Throw_When_Break_Is_Outside_The_Duty()
    {
        var breakShift = new BreakShift
        {
            TenantId = AbpSession.TenantId ?? 1,
            Code = "B1",
            NameEn = "Late break",
            NameAr = "Late break",
            StartTime = new TimeSpan(17, 0, 0),
            EndTime = new TimeSpan(18, 0, 0)
        };
        Context.BreakShifts.Add(breakShift);
        Context.SaveChanges();

        var service = CreateAppService();
        var dto = NewDuty("BR");
        dto.BreakShiftId = breakShift.Id;

        await Should.ThrowAsync<UserFriendlyException>(async () => await service.CreateOrEdit(dto));
    }

    [Fact]
    public async Task Should_Throw_On_Duplicate_Name()
    {
        var service = CreateAppService();
        await service.CreateOrEdit(NewDuty("U1"));

        var duplicate = NewDuty("U2");
        duplicate.NameEn = "Duty U1";

        await Should.ThrowAsync<UserFriendlyException>(async () => await service.CreateOrEdit(duplicate));
    }

    [Fact]
    public async Task Should_Generate_The_Next_Numeric_Code_When_Code_Is_Blank()
    {
        var service = CreateAppService();
        await service.CreateOrEdit(NewDuty("7"));

        var dto = NewDuty("X");
        dto.Code = null;
        await service.CreateOrEdit(dto);

        Context.Duties.Single(d => d.NameEn == "Duty X").Code.ShouldBe("8");
    }

    [Fact]
    public async Task Should_Copy_Duty_With_All_Fields_And_New_Code()
    {
        var service = CreateAppService();
        var source = NewDuty("5");
        source.StartTime = new TimeSpan(22, 0, 0);
        source.EndTime = new TimeSpan(6, 0, 0);
        source.IsNightShift = true;
        source.AllowTransStart = true;
        source.IsHalfDay = true;
        source.FlexiStartTime = new TimeSpan(21, 0, 0);
        await service.CreateOrEdit(source);
        var sourceId = Context.Duties.Single().Id;

        await service.Copy(new CopyDutyInput { DutyId = sourceId, NameEn = " Night Copy " });

        var copy = Context.Duties.Single(d => d.Id != sourceId);
        copy.NameEn.ShouldBe("Night Copy");
        copy.NameAr.ShouldBe("Night Copy");
        copy.Code.ShouldBe("6");
        copy.StartTime.ShouldBe(new TimeSpan(22, 0, 0));
        copy.EndTime.ShouldBe(new TimeSpan(6, 0, 0));
        copy.IsNightShift.ShouldBeTrue();
        copy.AllowTransStart.ShouldBeTrue();
        copy.IsHalfDay.ShouldBeTrue();
        copy.FlexiStartTime.ShouldBe(new TimeSpan(21, 0, 0));
    }

    [Fact]
    public async Task Should_Not_Copy_Duty_To_An_Existing_Name()
    {
        var service = CreateAppService();
        await service.CreateOrEdit(NewDuty("C1"));
        var sourceId = Context.Duties.Single().Id;

        await Should.ThrowAsync<UserFriendlyException>(async () =>
            await service.Copy(new CopyDutyInput { DutyId = sourceId, NameEn = "Duty C1" }));
    }

    [Fact]
    public async Task Should_Not_Delete_A_Duty_Used_By_A_DutyPeriod()
    {
        var service = CreateAppService();
        await service.CreateOrEdit(NewDuty("DEL1"));
        var dutyId = Context.Duties.Single().Id;

        Context.DutyPeriods.Add(new DutyPeriod
        {
            TenantId = AbpSession.TenantId ?? 1,
            Code = "P",
            NameEn = "P",
            NameAr = "P",
            WednesdayDutyId = dutyId
        });
        Context.SaveChanges();

        await Should.ThrowAsync<UserFriendlyException>(async () => await service.Delete(new Abp.Application.Services.Dto.EntityDto(dutyId)));
        Context.Duties.Count().ShouldBe(1);
    }

    [Fact]
    public async Task Should_Delete_An_Unused_Duty()
    {
        var service = CreateAppService();
        await service.CreateOrEdit(NewDuty("DEL2"));
        var dutyId = Context.Duties.Single().Id;

        await service.Delete(new Abp.Application.Services.Dto.EntityDto(dutyId));

        Context.Duties.Count().ShouldBe(0);
    }
}
