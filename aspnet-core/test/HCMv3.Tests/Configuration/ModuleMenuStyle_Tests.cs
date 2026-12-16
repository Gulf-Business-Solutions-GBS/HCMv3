using System.Threading.Tasks;
using Abp.Configuration;
using Abp.Runtime.Session;
using HCMv3.Configuration;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.Configuration;

public class ModuleMenuStyle_Tests : AppTestBase
{
    private readonly ISettingManager _settingManager;

    public ModuleMenuStyle_Tests()
    {
        _settingManager = Resolve<ISettingManager>();
    }

    [Theory]
    [InlineData("top", ModuleMenuStyles.Top)]
    [InlineData(" TOP ", ModuleMenuStyles.Top)]
    [InlineData("burger", ModuleMenuStyles.Burger)]
    [InlineData("something-else", ModuleMenuStyles.Burger)]
    [InlineData("", ModuleMenuStyles.Burger)]
    [InlineData(null, ModuleMenuStyles.Burger)]
    public void Should_Fall_Back_To_Burger_For_Unknown_Values(string value, string expected)
    {
        ModuleMenuStyles.Normalize(value).ShouldBe(expected);
    }

    [Theory]
    [InlineData("default")]
    [InlineData("theme14")]
    public async Task Should_Default_To_Burger_Menu(string theme)
    {
        (await _settingManager.GetSettingValueAsync(theme + "." + AppSettings.UiManagement.ModuleMenuStyle))
            .ShouldBe(ModuleMenuStyles.Burger);
    }

    [Theory]
    [InlineData("default")]
    [InlineData("theme14")]
    public async Task Should_Show_Global_Search_By_Default(string theme)
    {
        (await _settingManager.GetSettingValueAsync<bool>(theme + "." + AppSettings.UiManagement.SearchActive))
            .ShouldBeTrue();
    }

    [Fact]
    public async Task Should_Let_A_User_Differ_From_The_Tenant_Default()
    {
        var name = "default." + AppSettings.UiManagement.ModuleMenuStyle;
        var user = AbpSession.ToUserIdentifier();

        await _settingManager.ChangeSettingForTenantAsync(user.TenantId.Value, name, ModuleMenuStyles.Top);
        (await _settingManager.GetSettingValueForUserAsync(name, user)).ShouldBe(ModuleMenuStyles.Top);

        await _settingManager.ChangeSettingForUserAsync(user, name, ModuleMenuStyles.Burger);

        (await _settingManager.GetSettingValueForUserAsync(name, user)).ShouldBe(ModuleMenuStyles.Burger);
        (await _settingManager.GetSettingValueForTenantAsync(name, user.TenantId.Value)).ShouldBe(ModuleMenuStyles.Top);
    }
}
