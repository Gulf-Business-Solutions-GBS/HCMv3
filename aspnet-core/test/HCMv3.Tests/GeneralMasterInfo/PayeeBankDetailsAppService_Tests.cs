using System.Linq;
using System.Threading.Tasks;
using HCMv3.GeneralMasterInfo;
using HCMv3.GeneralMasterInfo.Dto;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.GeneralMasterInfo;

// ReSharper disable once InconsistentNaming
public class PayeeBankDetailsAppService_Tests : AppTestBase
{
    private readonly IPayeeBankDetailsAppService _appService;

    public PayeeBankDetailsAppService_Tests()
    {
        LoginAsDefaultTenantAdmin();
        _appService = Resolve<IPayeeBankDetailsAppService>();
    }

    private int CreateBank(string code)
    {
        Bank bank = null;
        UsingDbContext(context => bank = context.Set<Bank>().Add(new Bank
        {
            TenantId = AbpSession.TenantId ?? 1,
            Code = code,
            NameEn = code,
            NameAr = code
        }).Entity);
        return bank.Id;
    }

    private Task AddDetailAsync(int bankId, int payeeBankId, string bankCode) =>
        _appService.CreateOrEdit(new CreateOrEditPayeeBankDetailDto
        {
            BankId = bankId,
            PayeeBankId = payeeBankId,
            BankCode = bankCode
        });

    [Fact]
    public async Task Should_List_Only_The_Details_Of_The_Given_Bank()
    {
        //Arrange
        var payer = CreateBank("PBD1");
        var other = CreateBank("PBD2");
        await AddDetailAsync(payer, other, "A");
        await AddDetailAsync(other, payer, "B");

        //Act
        var result = await _appService.GetAll(new GetAllPayeeBankDetailsInput { BankId = payer, MaxResultCount = 100 });

        //Assert
        result.TotalCount.ShouldBe(1);
        result.Items.Single().BankCode.ShouldBe("A");
        result.Items.Single().PayeeBankName.ShouldBe("PBD2");
    }

    [Fact]
    public async Task Should_List_Every_Bank_When_No_Bank_Is_Given()
    {
        //Arrange
        var payer = CreateBank("PBD3");
        var other = CreateBank("PBD4");
        await AddDetailAsync(payer, other, "C");
        await AddDetailAsync(other, payer, "D");

        //Act
        var result = await _appService.GetAll(new GetAllPayeeBankDetailsInput { MaxResultCount = 100 });

        //Assert
        result.Items.Select(i => i.BankCode).ShouldContain("C");
        result.Items.Select(i => i.BankCode).ShouldContain("D");
    }
}
