using System.Threading.Tasks;
using HCMv3.GeneralMasterInfo;
using HCMv3.PayrollManagement;
using HCMv3.PayrollManagement.Dto;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.PayrollManagement;

/// <summary>
/// A step's Action Type points at an absence type (Leave) or a disciplinary type (Violation), as in LHRMS.
/// </summary>
// ReSharper disable once InconsistentNaming
public class AbsenceViolationRuleDetailsAppService_ActionTypes_Tests : PayrollManagementAppServiceTestBase
{
    private AbsenceViolationRuleDetailsAppService CreateAppService()
    {
        return CreateService(() => new AbsenceViolationRuleDetailsAppService(
            FakeRepository.For<AbsenceViolationRuleDetail>(Context),
            FakeRepository.For<AbsenceType>(Context),
            FakeRepository.For<DisciplinaryType>(Context)));
    }

    private int CreateRule()
    {
        var entity = new AbsenceViolationRule { TenantId = AbpSession.TenantId ?? 1, Code = "AVR", NameEn = "AVR", NameAr = "AVR" };
        Context.AbsenceViolationRules.Add(entity);
        Context.SaveChanges();
        return entity.Id;
    }

    private int CreateAbsenceType(string name)
    {
        var entity = new AbsenceType { TenantId = AbpSession.TenantId ?? 1, Code = name, NameEn = name, NameAr = name };
        Context.AbsenceTypes.Add(entity);
        Context.SaveChanges();
        return entity.Id;
    }

    private int CreateDisciplinaryType(string name)
    {
        var entity = new DisciplinaryType { TenantId = AbpSession.TenantId ?? 1, Code = name, NameEn = name, NameAr = name };
        Context.DisciplinaryTypes.Add(entity);
        Context.SaveChanges();
        return entity.Id;
    }

    [Fact]
    public async Task Should_Offer_Absence_Types_For_Leave()
    {
        CreateAbsenceType("Unpaid Leave");
        CreateDisciplinaryType("Warning");

        var options = await CreateAppService().GetActionTypeOptions(new GetActionTypeOptionsInput { Action = AbsenceViolationAction.Leave });

        options.ShouldHaveSingleItem().NameEn.ShouldBe("Unpaid Leave");
    }

    [Fact]
    public async Task Should_Offer_Disciplinary_Types_For_Violation()
    {
        CreateAbsenceType("Unpaid Leave");
        CreateDisciplinaryType("Warning");

        var options = await CreateAppService().GetActionTypeOptions(new GetActionTypeOptionsInput { Action = AbsenceViolationAction.Violation });

        options.ShouldHaveSingleItem().NameEn.ShouldBe("Warning");
    }

    [Fact]
    public async Task Should_Offer_Nothing_For_Notification()
    {
        CreateAbsenceType("Unpaid Leave");
        CreateDisciplinaryType("Warning");

        var options = await CreateAppService().GetActionTypeOptions(new GetActionTypeOptionsInput { Action = AbsenceViolationAction.Notification });

        options.ShouldBeEmpty();
    }

    [Fact]
    public async Task Should_List_Action_Type_Name_From_The_Table_The_Action_Points_At()
    {
        var ruleId = CreateRule();
        var absenceTypeId = CreateAbsenceType("Unpaid Leave");
        var disciplinaryTypeId = CreateDisciplinaryType("Warning");
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditAbsenceViolationRuleDetailDto
        {
            AbsenceViolationRuleId = ruleId, Step = 1, DayInterval = 1,
            Action = AbsenceViolationAction.Violation, ActionTypeId = disciplinaryTypeId
        });
        await service.CreateOrEdit(new CreateOrEditAbsenceViolationRuleDetailDto
        {
            AbsenceViolationRuleId = ruleId, Step = 2, DayInterval = 3,
            Action = AbsenceViolationAction.Leave, ActionTypeId = absenceTypeId
        });

        var result = await service.GetAll(new GetAllAbsenceViolationRuleDetailsInput { AbsenceViolationRuleId = ruleId });

        result.Items[0].ActionTypeName.ShouldBe("Warning");
        result.Items[1].ActionTypeName.ShouldBe("Unpaid Leave");
    }

    [Fact]
    public async Task Should_Leave_Action_Type_Name_Empty_For_Notification()
    {
        var ruleId = CreateRule();
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditAbsenceViolationRuleDetailDto
        {
            AbsenceViolationRuleId = ruleId, Step = 1, DayInterval = 1, Action = AbsenceViolationAction.Notification
        });

        var result = await service.GetAll(new GetAllAbsenceViolationRuleDetailsInput { AbsenceViolationRuleId = ruleId });

        result.Items[0].ActionTypeName.ShouldBeNull();
    }
}
