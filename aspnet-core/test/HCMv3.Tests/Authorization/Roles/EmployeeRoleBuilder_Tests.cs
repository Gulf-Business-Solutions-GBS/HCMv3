using System.Linq;
using Abp.Authorization.Roles;
using HCMv3.Authorization.Roles;
using HCMv3.Migrations.Seed.Tenants;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.Authorization.Roles;

/// <summary>
/// The self-service role carries legacy HRMS's name, "Default Users". Tenants seeded before that have it as
/// "Employee"; the seeder renames it in place.
/// </summary>
// ReSharper disable once InconsistentNaming
public class EmployeeRoleBuilder_Tests : AppTestBase
{
    private const int TenantId = 1;

    private Role RoleNamed(string name)
    {
        return UsingDbContext(context => context.Roles
            .IgnoreQueryFilters()
            .SingleOrDefault(r => r.TenantId == TenantId && r.Name == name && !r.IsDeleted));
    }

    [Fact]
    public void Should_Seed_The_Role_As_Default_Users()
    {
        var role = RoleNamed(StaticRoleNames.Tenants.DefaultUsers);

        role.ShouldNotBeNull();
        role.DisplayName.ShouldBe("Default Users");
        role.IsStatic.ShouldBeTrue();
        RoleNamed(StaticRoleNames.Tenants.FormerEmployee).ShouldBeNull();
    }

    [Fact]
    public void Should_Rename_A_Former_Employee_Role_In_Place_Keeping_Its_Permissions()
    {
        // Arrange: the tenant as it was seeded before the rename.
        var roleId = RoleNamed(StaticRoleNames.Tenants.DefaultUsers).Id;
        UsingDbContext(context =>
        {
            var role = context.Roles.IgnoreQueryFilters().Single(r => r.Id == roleId);
            role.Name = StaticRoleNames.Tenants.FormerEmployee;
            role.DisplayName = StaticRoleNames.Tenants.FormerEmployee;
            role.SetNormalizedName();
        });
        var permissionsBefore = UsingDbContext(context => context.Permissions
            .IgnoreQueryFilters().OfType<RolePermissionSetting>().Count(p => p.RoleId == roleId));

        // Act
        UsingDbContext(context => new EmployeeRoleBuilder(context, TenantId).Create());

        // Assert
        var renamed = RoleNamed(StaticRoleNames.Tenants.DefaultUsers);
        renamed.Id.ShouldBe(roleId);
        renamed.DisplayName.ShouldBe("Default Users");
        renamed.NormalizedName.ShouldBe("DEFAULT USERS");
        RoleNamed(StaticRoleNames.Tenants.FormerEmployee).ShouldBeNull();
        UsingDbContext(context => context.Permissions
            .IgnoreQueryFilters().OfType<RolePermissionSetting>().Count(p => p.RoleId == roleId))
            .ShouldBe(permissionsBefore);
    }

    [Fact]
    public void Should_Leave_A_Non_Static_Role_Called_Employee_Alone()
    {
        UsingDbContext(context =>
        {
            context.Roles.Add(new Role(TenantId, StaticRoleNames.Tenants.FormerEmployee, "Employee") { IsStatic = false });
        });

        UsingDbContext(context => new EmployeeRoleBuilder(context, TenantId).Create());

        RoleNamed(StaticRoleNames.Tenants.FormerEmployee).ShouldNotBeNull();
        UsingDbContext(context => context.Roles.IgnoreQueryFilters()
            .Count(r => r.TenantId == TenantId && r.Name == StaticRoleNames.Tenants.DefaultUsers && !r.IsDeleted))
            .ShouldBe(1);
    }
}
