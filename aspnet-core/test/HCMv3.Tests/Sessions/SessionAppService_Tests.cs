using System.Threading.Tasks;
using HCMv3.Sessions;
using HCMv3.SystemSettings;
using HCMv3.Test.Base;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.Sessions;

// ReSharper disable once InconsistentNaming
public class SessionAppService_Tests : AppTestBase
{
    private readonly ISessionAppService _sessionAppService;

    public SessionAppService_Tests()
    {
        _sessionAppService = Resolve<ISessionAppService>();
    }

    [MultiTenantFact]
    public async Task Should_Get_Current_User_When_Logged_In_As_Host()
    {
        //Arrange
        LoginAsHostAdmin();

        //Act
        var output = await _sessionAppService.GetCurrentLoginInformations();

        //Assert
        var currentUser = await GetCurrentUserAsync();
        output.User.ShouldNotBe(null);
        output.User.Name.ShouldBe(currentUser.Name);
        output.User.Surname.ShouldBe(currentUser.Surname);

        output.Tenant.ShouldBe(null);
    }

    [Fact]
    public async Task Should_Get_Current_User_And_Tenant_When_Logged_In_As_Tenant()
    {
        //Act
        var output = await _sessionAppService.GetCurrentLoginInformations();

        //Assert
        var currentUser = await GetCurrentUserAsync();
        var currentTenant = await GetCurrentTenantAsync();

        output.User.ShouldNotBe(null);
        output.User.Name.ShouldBe(currentUser.Name);

        output.Tenant.ShouldNotBe(null);
        output.Tenant.Name.ShouldBe(currentTenant.Name);

        output.Application.Version.ShouldBe(AppVersionHelper.Version);
        output.Application.ReleaseDate.ShouldBe(AppVersionHelper.ReleaseDate);
    }

    /// <summary>
    /// Legacy <c>Module.cs</c> read <c>ManageNotificationSettings.DisableNotificationWindow</c> at logon to
    /// decide whether notifications pop up by themselves; the client gets it with the session.
    /// </summary>
    [Fact]
    public async Task Should_Send_DisableNotificationWindow_With_The_Tenant()
    {
        //Arrange
        var tenantId = AbpSession.TenantId.Value;
        UsingDbContext(context =>
        {
            context.ManageNotificationSettingses.Add(new ManageNotificationSettings
            {
                TenantId = tenantId,
                DisableNotificationWindow = true
            });
        });

        //Act
        var output = await _sessionAppService.GetCurrentLoginInformations();

        //Assert
        output.Tenant.DisableNotificationWindow.ShouldBeTrue();
    }

    [Fact]
    public async Task Should_Leave_The_Notification_Window_On_By_Default()
    {
        //Act
        var output = await _sessionAppService.GetCurrentLoginInformations();

        //Assert
        output.Tenant.DisableNotificationWindow.ShouldBeFalse();
    }

    /// <summary>
    /// Legacy <c>Module.cs</c> applied the General Settings date and time formats to every field at startup;
    /// the client gets them with the session so its screens can do the same.
    /// </summary>
    [Fact]
    public async Task Should_Send_The_Date_And_Time_Formats_Of_General_Settings_With_The_Tenant()
    {
        //Arrange
        var tenantId = AbpSession.TenantId.Value;
        UsingDbContext(context =>
        {
            context.ManageGeneralSettingses.Add(new ManageGeneralSettings
            {
                TenantId = tenantId,
                DateEditMask = " dd-MMM-yyyy ",
                DateDisplayFormat = "{0:dd-MMM-yyyy}",
                TimeEditMask = "hh:mm tt",
                TimeDisplayFormat = "{0:hh\\:mm tt}"
            });
        });

        //Act
        var output = await _sessionAppService.GetCurrentLoginInformations();

        //Assert
        output.Tenant.DateEditMask.ShouldBe("dd-MMM-yyyy");
        output.Tenant.DateDisplayFormat.ShouldBe("{0:dd-MMM-yyyy}");
        output.Tenant.TimeEditMask.ShouldBe("hh:mm tt");
        output.Tenant.TimeDisplayFormat.ShouldBe("{0:hh\\:mm tt}");
    }

    [Fact]
    public async Task Should_Send_The_Legacy_Default_Formats_When_General_Settings_Leaves_Them_Blank()
    {
        //Arrange
        var tenantId = AbpSession.TenantId.Value;
        UsingDbContext(context =>
        {
            context.ManageGeneralSettingses.Add(new ManageGeneralSettings
            {
                TenantId = tenantId,
                DateEditMask = "",
                DateDisplayFormat = null,
                TimeEditMask = "  ",
                TimeDisplayFormat = ""
            });
        });

        //Act
        var output = await _sessionAppService.GetCurrentLoginInformations();

        //Assert
        output.Tenant.DateEditMask.ShouldBe("dd/MM/yyyy");
        output.Tenant.DateDisplayFormat.ShouldBe("{0:dd/MM/yyyy}");
        output.Tenant.TimeEditMask.ShouldBe("HH:mm");
        output.Tenant.TimeDisplayFormat.ShouldBe("{0:HH\\:mm}");
    }
}
