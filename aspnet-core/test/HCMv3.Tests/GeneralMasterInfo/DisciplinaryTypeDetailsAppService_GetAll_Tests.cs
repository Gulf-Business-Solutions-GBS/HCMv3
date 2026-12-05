using System.Linq;
using System.Threading.Tasks;
using HCMv3.GeneralMasterInfo;
using HCMv3.GeneralMasterInfo.Dto;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.GeneralMasterInfo;

/// <summary>
/// The escalation steps of a violation type, as the Detail tab of the Violation Type screen lists them.
/// </summary>
// ReSharper disable once InconsistentNaming
public class DisciplinaryTypeDetailsAppService_GetAll_Tests : AppTestBase
{
    private readonly IDisciplinaryTypeDetailsAppService _appService;

    public DisciplinaryTypeDetailsAppService_GetAll_Tests()
    {
        LoginAsDefaultTenantAdmin();
        _appService = Resolve<IDisciplinaryTypeDetailsAppService>();
    }

    private int AddTypeWithSteps(string code, params int[] counts)
    {
        var typeId = 0;
        UsingDbContext(context =>
        {
            var type = context.Set<DisciplinaryType>().Add(new DisciplinaryType
            {
                TenantId = AbpSession.TenantId ?? 1,
                Code = code,
                NameEn = code,
                NameAr = code
            }).Entity;
            context.SaveChanges();
            typeId = type.Id;

            foreach (var count in counts)
            {
                context.Set<DisciplinaryTypeDetail>().Add(new DisciplinaryTypeDetail
                {
                    TenantId = AbpSession.TenantId ?? 1,
                    DisciplinaryTypeId = type.Id,
                    DisciplinaryCount = count
                });
            }
        });
        return typeId;
    }

    [Fact]
    public async Task Should_List_Only_The_Steps_Of_The_Given_Violation_Type()
    {
        // Arrange
        var typeId = AddTypeWithSteps("VT-STEPS-A", 1, 2, 3);
        AddTypeWithSteps("VT-STEPS-B", 1);

        // Act
        var result = await _appService.GetAll(new GetAllDisciplinaryTypeDetailsInput
        {
            DisciplinaryTypeId = typeId,
            Sorting = "DisciplinaryCount ASC",
            MaxResultCount = 100
        });

        // Assert
        result.TotalCount.ShouldBe(3);
        result.Items.ShouldAllBe(i => i.DisciplinaryTypeId == typeId);
        result.Items.Select(i => i.DisciplinaryCount).ShouldBe(new[] { 1, 2, 3 });
    }

    [Fact]
    public async Task Should_List_Every_Step_When_No_Violation_Type_Is_Given()
    {
        // Arrange
        var firstId = AddTypeWithSteps("VT-STEPS-C", 1, 2);
        var secondId = AddTypeWithSteps("VT-STEPS-D", 1);

        // Act
        var result = await _appService.GetAll(new GetAllDisciplinaryTypeDetailsInput { MaxResultCount = 1000 });

        // Assert
        result.Items.Count(i => i.DisciplinaryTypeId == firstId).ShouldBe(2);
        result.Items.Count(i => i.DisciplinaryTypeId == secondId).ShouldBe(1);
    }
}
