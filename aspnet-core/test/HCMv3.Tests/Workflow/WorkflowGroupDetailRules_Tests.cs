using HCMv3.Workflow;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.Workflow;

/// <summary>The per-request-type rules ported from legacy <c>WorkflowGroupDetail</c>.</summary>
// ReSharper disable once InconsistentNaming
public class WorkflowGroupDetailRules_Tests
{
    [Theory]
    [InlineData(WorkflowSubTypeSources.AbsenceType, "LeaveType")]
    [InlineData(WorkflowSubTypeSources.DocumentType, "DocumentType")]
    [InlineData(WorkflowSubTypeSources.DisciplinaryType, "ViolationType")]
    [InlineData(WorkflowSubTypeSources.PersonalAction, "PersonalAction")]
    [InlineData(WorkflowSubTypeSources.HRServiceType, "ServiceType")]
    [InlineData(WorkflowSubTypeSources.ITServiceType, "ServiceType")]
    [InlineData(WorkflowSubTypeSources.FormType, "FormType")]
    [InlineData(WorkflowSubTypeSources.LoanType, "LoanType")]
    [InlineData(WorkflowSubTypeSources.AttendanceType, "AttendanceType")]
    [InlineData(WorkflowSubTypeSources.TransType, "PunchType")]
    [InlineData(WorkflowSubTypeSources.ClearanceRequestType, "ClearanceType")]
    [InlineData(WorkflowSubTypeSources.TravelType, "TravelType")]
    [InlineData(null, "RequestSubType")]
    [InlineData("NotATable", "RequestSubType")]
    public void Should_Caption_SubType_By_Its_Source(string source, string expectedKey)
    {
        WorkflowGroupDetailRules.SubTypeCaptionKey(source).ShouldBe(expectedKey);
    }

    [Theory]
    [InlineData("AbsenceRequest", WorkflowSubTypeSources.AbsenceType)]
    [InlineData("EmployeeAbsenceRequest", WorkflowSubTypeSources.AbsenceType)]
    [InlineData("EmployeeAbsence", null)]
    [InlineData("EmployeeLoan", null)]
    [InlineData(null, null)]
    public void Should_Offer_Custom_SubType_Only_On_Absence_Request_Types(string requestTypeName, string expectedSource)
    {
        WorkflowGroupDetailRules.CustomSubTypeSource(requestTypeName).ShouldBe(expectedSource);
    }

    [Fact]
    public void Should_List_Only_Active_Leave_Types()
    {
        WorkflowGroupDetailRules.SubTypeFilter(WorkflowSubTypeSources.AbsenceType, "EmployeeAbsence")
            .ShouldBe(("IsActive", true));
    }

    [Fact]
    public void Should_List_Letter_Types_For_Letter_Requests_And_Other_Document_Types_For_Document_Requests()
    {
        WorkflowGroupDetailRules.SubTypeFilter(WorkflowSubTypeSources.DocumentType, "EmployeeLetterRequest")
            .ShouldBe(("IsLetterType", true));
        WorkflowGroupDetailRules.SubTypeFilter(WorkflowSubTypeSources.DocumentType, "EmployeeDocument")
            .ShouldBe(("IsLetterType", false));
    }

    [Fact]
    public void Should_Not_Restrict_Other_SubType_Lists()
    {
        WorkflowGroupDetailRules.SubTypeFilter(WorkflowSubTypeSources.DocumentType, "EmployeeDocumentMvmt").ShouldBeNull();
        WorkflowGroupDetailRules.SubTypeFilter(WorkflowSubTypeSources.LoanType, "EmployeeLoan").ShouldBeNull();
        WorkflowGroupDetailRules.SubTypeFilter(null, "EmployeeAsset").ShouldBeNull();
    }
}
