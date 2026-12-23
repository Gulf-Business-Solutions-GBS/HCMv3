using System.Linq;
using HCMv3.Common;
using HCMv3.GeneralMasterInfo;
using HCMv3.PersonnelAdministration;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.Common;

/// <summary>
/// The legacy NameEn setter: an empty Arabic name takes the English name, and a filled one is never touched.
/// The first half pins the rule itself; the second half proves every save actually passes through it.
/// </summary>
// ReSharper disable once InconsistentNaming
public class NameArFromNameEn_Tests : AppTestBase
{
    private class Named
    {
        public string NameEn { get; set; }
        public string NameAr { get; set; }
    }

    private class EnglishOnly
    {
        public string NameEn { get; set; }
    }

    private class ReadOnlyArabic
    {
        public string NameEn { get; set; }
        public string NameAr => null;
    }

    public NameArFromNameEn_Tests()
    {
        LoginAsDefaultTenantAdmin();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Should_Fill_Empty_NameAr_From_NameEn(string emptyNameAr)
    {
        var record = new Named { NameEn = "Kuwait", NameAr = emptyNameAr };

        NameArFromNameEn.Apply(record).ShouldBeTrue();

        record.NameAr.ShouldBe("Kuwait");
    }

    [Fact]
    public void Should_Keep_NameAr_That_Is_Already_Filled()
    {
        var record = new Named { NameEn = "Kuwait", NameAr = "الكويت" };

        NameArFromNameEn.Apply(record).ShouldBeFalse();

        record.NameAr.ShouldBe("الكويت");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void Should_Leave_NameAr_Empty_When_NameEn_Is_Empty(string emptyNameEn)
    {
        var record = new Named { NameEn = emptyNameEn, NameAr = null };

        NameArFromNameEn.Apply(record).ShouldBeFalse();

        record.NameAr.ShouldBeNull();
    }

    [Fact]
    public void Should_Ignore_Objects_Without_A_Writable_Name_Pair()
    {
        NameArFromNameEn.Apply(null).ShouldBeFalse();
        NameArFromNameEn.Apply(new EnglishOnly { NameEn = "Kuwait" }).ShouldBeFalse();
        NameArFromNameEn.Apply(new ReadOnlyArabic { NameEn = "Kuwait" }).ShouldBeFalse();
    }

    [Fact]
    public void Should_Not_Copy_Employee_Name_Parts()
    {
        // Legacy required both First Name (En) and First Name (Ar) to be typed; it copied nothing.
        var employee = new Employee { FirstNameEn = "Ahmed", FirstNameAr = null };

        NameArFromNameEn.Apply(employee).ShouldBeFalse();

        employee.FirstNameAr.ShouldBeNull();
    }

    [Fact]
    public void Should_Fill_Empty_NameAr_When_A_Record_Is_Inserted()
    {
        UsingDbContext(context =>
        {
            context.Countries.Add(new Country { TenantId = AbpSession.TenantId ?? 1, Code = "NAR1", NameEn = "Kuwait" });
        });

        UsingDbContext(context => context.Countries.Single(c => c.Code == "NAR1").NameAr.ShouldBe("Kuwait"));
    }

    [Fact]
    public void Should_Keep_Typed_NameAr_When_A_Record_Is_Inserted()
    {
        UsingDbContext(context =>
        {
            context.Countries.Add(new Country
            {
                TenantId = AbpSession.TenantId ?? 1, Code = "NAR2", NameEn = "Kuwait", NameAr = "الكويت"
            });
        });

        UsingDbContext(context => context.Countries.Single(c => c.Code == "NAR2").NameAr.ShouldBe("الكويت"));
    }

    [Fact]
    public void Should_Fill_NameAr_That_Was_Emptied_When_A_Record_Is_Updated()
    {
        UsingDbContext(context =>
        {
            context.Countries.Add(new Country
            {
                TenantId = AbpSession.TenantId ?? 1, Code = "NAR3", NameEn = "Kuwait", NameAr = "الكويت"
            });
        });

        UsingDbContext(context =>
        {
            var country = context.Countries.Single(c => c.Code == "NAR3");
            country.NameEn = "State of Kuwait";
            country.NameAr = "";
        });

        UsingDbContext(context => context.Countries.Single(c => c.Code == "NAR3").NameAr.ShouldBe("State of Kuwait"));
    }

    [Fact]
    public void Should_Not_Follow_A_Later_Change_To_NameEn()
    {
        UsingDbContext(context =>
        {
            context.Countries.Add(new Country { TenantId = AbpSession.TenantId ?? 1, Code = "NAR4", NameEn = "Kuwait" });
        });

        UsingDbContext(context => context.Countries.Single(c => c.Code == "NAR4").NameEn = "State of Kuwait");

        UsingDbContext(context => context.Countries.Single(c => c.Code == "NAR4").NameAr.ShouldBe("Kuwait"));
    }
}
