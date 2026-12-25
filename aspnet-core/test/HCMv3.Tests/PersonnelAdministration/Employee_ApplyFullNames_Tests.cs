using HCMv3.PersonnelAdministration;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.PersonnelAdministration;

// ReSharper disable once InconsistentNaming
public class Employee_ApplyFullNames_Tests : AppTestBase
{
    [Theory]
    [InlineData("Ahmed Ali", "Ahmed", null, null, "Ali")]
    [InlineData("Ahmed Ali Hassan", "Ahmed", "Ali", null, "Hassan")]
    [InlineData("  Ahmed  Ali Hassan\u00A0Salem ", "Ahmed", "Ali", "Hassan", "Salem")]
    [InlineData("Ahmed Ali Hassan Al Salem", "Ahmed", "Ali", "Hassan", "Al Salem")]
    public void SplitFullName_Should_Fill_The_Parts_In_Order(string full, string first, string second, string third, string last)
    {
        Employee.SplitFullName(full).ShouldBe((first, second, third, last));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    [InlineData("Ahmed")]
    public void SplitFullName_Should_Refuse_Fewer_Than_Two_Words(string full)
    {
        Employee.SplitFullName(full).ShouldBeNull();
    }

    [Fact]
    public void Should_Join_All_Four_Name_Parts_In_Both_Languages()
    {
        var employee = new Employee
        {
            FirstNameEn = "John", SecondNameEn = "Paul", ThirdNameEn = "George", LastNameEn = "Doe",
            FirstNameAr = "جون", SecondNameAr = "بول", ThirdNameAr = "جورج", LastNameAr = "دو"
        };

        employee.ApplyFullNames();

        employee.FullNameEn.ShouldBe("John Paul George Doe");
        employee.FullNameAr.ShouldBe("جون بول جورج دو");
    }

    [Fact]
    public void Should_Skip_Blank_Name_Parts()
    {
        var employee = new Employee
        {
            FirstNameEn = "John", SecondNameEn = " ", ThirdNameEn = null, LastNameEn = "Doe",
            FirstNameAr = "جون", SecondNameAr = "", LastNameAr = "دو"
        };

        employee.ApplyFullNames();

        employee.FullNameEn.ShouldBe("John Doe");
        employee.FullNameAr.ShouldBe("جون دو");
    }
}
