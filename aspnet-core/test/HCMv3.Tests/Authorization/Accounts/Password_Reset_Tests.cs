using System;
using System.Threading.Tasks;
using Abp.Localization;
using Abp.Timing;
using Abp.UI;
using Castle.MicroKernel.Registration;
using Microsoft.AspNetCore.Identity;
using HCMv3.Authorization;
using HCMv3.Authorization.Accounts;
using HCMv3.Authorization.Accounts.Dto;
using HCMv3.Authorization.Users;
using NSubstitute;
using Shouldly;
using Xunit;


namespace HCMv3.Tests.Authorization.Accounts;

// ReSharper disable once InconsistentNaming
public class Password_Reset_Tests : AppTestBase
{
    [Fact]
    public async Task Should_Reset_Password()
    {
        //Arrange

        var user = await GetCurrentUserAsync();

        string passResetCode = null;

        var fakeUserEmailer = Substitute.For<IUserEmailer>();
        var localUser = user;
        fakeUserEmailer.SendPasswordResetLinkAsync(Arg.Any<User>(), Arg.Any<string>()).Returns(callInfo =>
        {
            var calledUser = callInfo.Arg<User>();
            calledUser.EmailAddress.ShouldBe(localUser.EmailAddress);
            passResetCode =
                calledUser.PasswordResetCode; //Getting the password reset code sent to the email address
            return Task.CompletedTask;
        });

        LocalIocManager.IocContainer.Register(Component.For<IUserEmailer>().Instance(fakeUserEmailer).IsDefault());

        var accountAppService = Resolve<IAccountAppService>();

        //Act

        await accountAppService.SendPasswordResetCode(
            new SendPasswordResetCodeInput
            {
                EmailAddress = user.EmailAddress
            }
        );

        await accountAppService.ResetPassword(
            new ResetPasswordInput
            {
                Password = "New@Passw0rd",
                ResetCode = passResetCode,
                UserId = user.Id,
                ExpireDate = Clock.Now.AddDays(1)
            }
        );

        //Assert

        user = await GetCurrentUserAsync();
        LocalIocManager
            .Resolve<IPasswordHasher<User>>()
            .VerifyHashedPassword(user, user.Password, "New@Passw0rd")
            .ShouldBe(PasswordVerificationResult.Success);
    }

    [Fact]
    public async Task Should_Not_Reset_Password_When_ResetCode_Is_Expired()
    {
        var exception = await Assert.ThrowsAsync<UserFriendlyException>(async () =>
        {
            var user = await GetCurrentUserAsync();
            var expireDate = Clock.Now.AddDays(-1);
            string resetCode = null;

            var fakeUserMailer = Substitute.For<IUserEmailer>();
            fakeUserMailer.SendPasswordResetLinkAsync(Arg.Any<User>(), Arg.Any<string>()).Returns(callInfo =>
            {
                var calledUser = callInfo.Arg<User>();
                calledUser.EmailAddress.ShouldBe(user.EmailAddress);
                resetCode = calledUser.PasswordResetCode; //Getting the confirmation code sent to the email address
                return Task.CompletedTask;
            });

            LocalIocManager.IocContainer.Register(
                Component.For<IUserEmailer>().Instance(fakeUserMailer).IsDefault());

            var accountAppService = Resolve<IAccountAppService>();

            await accountAppService.SendPasswordResetCode(new SendPasswordResetCodeInput
            {
                EmailAddress = user.EmailAddress
            });

            await accountAppService.ResetPassword(new ResetPasswordInput
            {
                UserId = user.Id,
                ResetCode = resetCode,
                Password = "123qwe",
                ExpireDate = expireDate
            });

            user.PasswordResetCode.ShouldBe(null);
        });

        var localizationManager = Resolve<ILocalizationManager>();

        exception.Message.ShouldContain(localizationManager.GetString(HCMv3Consts.LocalizationSourceName,
            "PasswordResetLinkExpired"));
    }

    [Fact]
    public async Task Should_Change_Password_With_Code_Issued_At_Login_And_Clear_The_Flag()
    {
        //Arrange: what TokenAuthController.Authenticate does for a user who must change password
        var resetCode = await ArrangeForcedPasswordChangeAsync();
        var user = await GetCurrentUserAsync();
        var accountAppService = Resolve<IAccountAppService>();

        //Act
        var output = await accountAppService.ResetPassword(new ResetPasswordInput
        {
            UserId = user.Id,
            ResetCode = resetCode,
            Password = "New@Passw0rd",
            ExpireDate = Clock.Now.AddDays(1)
        });

        //Assert
        output.CanLogin.ShouldBeTrue();
        output.UserName.ShouldBe(user.UserName);

        user = await GetCurrentUserAsync();
        user.ShouldChangePasswordOnNextLogin.ShouldBeFalse();
        user.PasswordResetCode.ShouldBeNull();
    }

    [Fact]
    public async Task Should_Not_Reset_Password_Twice_With_The_Same_ResetCode()
    {
        //Arrange
        var resetCode = await ArrangeForcedPasswordChangeAsync();
        var user = await GetCurrentUserAsync();
        var accountAppService = Resolve<IAccountAppService>();

        var input = new ResetPasswordInput
        {
            UserId = user.Id,
            ResetCode = resetCode,
            Password = "New@Passw0rd",
            ExpireDate = Clock.Now.AddDays(1)
        };

        await accountAppService.ResetPassword(input);

        //Act
        var exception = await Assert.ThrowsAsync<UserFriendlyException>(
            async () => await accountAppService.ResetPassword(input)
        );

        //Assert
        exception.Code.ShouldBe(AccountErrorCodes.InvalidPasswordResetCode);
    }

    [Fact]
    public async Task Should_Not_Reset_Password_With_A_ResetCode_Replaced_By_A_Newer_Login()
    {
        //Arrange
        var oldResetCode = await ArrangeForcedPasswordChangeAsync();
        var newResetCode = await ArrangeForcedPasswordChangeAsync();
        newResetCode.ShouldNotBe(oldResetCode);

        var user = await GetCurrentUserAsync();
        var accountAppService = Resolve<IAccountAppService>();

        //Act
        var exception = await Assert.ThrowsAsync<UserFriendlyException>(async () =>
            await accountAppService.ResetPassword(new ResetPasswordInput
            {
                UserId = user.Id,
                ResetCode = oldResetCode,
                Password = "New@Passw0rd",
                ExpireDate = Clock.Now.AddDays(1)
            })
        );

        //Assert
        exception.Code.ShouldBe(AccountErrorCodes.InvalidPasswordResetCode);

        var localizationManager = Resolve<ILocalizationManager>();
        exception.Message.ShouldBe(localizationManager.GetString(HCMv3Consts.LocalizationSourceName,
            "InvalidPasswordResetCode"));

        user = await GetCurrentUserAsync();
        user.ShouldChangePasswordOnNextLogin.ShouldBeTrue();
        user.PasswordResetCode.ShouldBe(newResetCode);
    }

    private async Task<string> ArrangeForcedPasswordChangeAsync()
    {
        var userId = (await GetCurrentUserAsync()).Id;
        string resetCode = null;

        await UsingDbContextAsync(async context =>
        {
            var user = await context.Users.FindAsync(userId);
            user.ShouldChangePasswordOnNextLogin = true;
            user.SetNewPasswordResetCode();
            resetCode = user.PasswordResetCode;
        });

        return resetCode;
    }
}