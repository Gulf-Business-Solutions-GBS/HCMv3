using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.UI;
using HCMv3.SurveyManagement;
using HCMv3.SurveyManagement.Dto;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.SurveyManagement;

// ReSharper disable once InconsistentNaming
public class EmployeeSurveysAppService_Tests : SurveyManagementAppServiceTestBase
{
    private EmployeeSurveysAppService CreateAppService()
    {
        return CreateService(() => new EmployeeSurveysAppService(
            FakeRepository.For<EmployeeSurvey>(Context),
            FakeRepository.For<EmployeeSurveyDetail>(Context),
            FakeRepository.For<SurveyDetail>(Context)));
    }

    private int CreateSurvey()
    {
        var entity = new Survey
        {
            TenantId = AbpSession.TenantId ?? 1,
            Code = "S1",
            NameEn = "Survey",
            NameAr = "استبيان",
            StartDate = new DateTime(2026, 1, 1),
            EndDate = new DateTime(2026, 1, 31)
        };
        Context.Surveys.Add(entity);
        Context.SaveChanges();
        return entity.Id;
    }

    [Fact]
    public async Task Should_Create_And_Retrieve_EmployeeSurvey()
    {
        var employeeId = CreateEmployee();
        var surveyId = CreateSurvey();
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditEmployeeSurveyDto
        {
            EmployeeId = employeeId,
            SurveyId = surveyId
        });

        var result = await service.GetAll(new GetAllEmployeeSurveysInput { EmployeeId = employeeId });
        result.TotalCount.ShouldBe(1);
        result.Items[0].SurveyId.ShouldBe(surveyId);
    }

    private int CreateQuestion(int surveyId, int orderNo, string question)
    {
        var entity = new SurveyDetail
        {
            TenantId = AbpSession.TenantId ?? 1,
            SurveyId = surveyId,
            OrderNo = orderNo,
            Question = question,
            QuestionType = QuestionType.TextBox
        };
        Context.SurveyDetails.Add(entity);
        Context.SaveChanges();
        return entity.Id;
    }

    [Fact]
    public async Task Should_Return_Employee_Name_In_The_List()
    {
        var employeeId = CreateEmployee();
        var surveyId = CreateSurvey();
        var service = CreateAppService();
        await service.CreateOrEdit(new CreateOrEditEmployeeSurveyDto { EmployeeId = employeeId, SurveyId = surveyId });

        var result = await service.GetAll(new GetAllEmployeeSurveysInput());

        result.Items[0].EmployeeName.ShouldBe(Context.Employees.Single().FullNameEn);
        result.Items[0].SurveyNameEn.ShouldBe("Survey");
    }

    [Fact]
    public async Task Should_Return_Survey_Questions_In_OrderNo_Order()
    {
        var surveyId = CreateSurvey();
        CreateQuestion(surveyId, 2, "Second");
        CreateQuestion(surveyId, 1, "First");
        var service = CreateAppService();

        var questions = await service.GetSurveyQuestions(new EntityDto(surveyId));

        questions.Select(q => q.Question).ShouldBe(new[] { "First", "Second" });
    }

    [Fact]
    public async Task Should_Save_Answers_With_The_Employee_Survey()
    {
        var employeeId = CreateEmployee();
        var surveyId = CreateSurvey();
        var q1 = CreateQuestion(surveyId, 1, "First");
        var q2 = CreateQuestion(surveyId, 2, "Second");
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditEmployeeSurveyDto
        {
            EmployeeId = employeeId,
            SurveyId = surveyId,
            Answers = new List<CreateOrEditEmployeeSurveyDetailDto>
            {
                new CreateOrEditEmployeeSurveyDetailDto { QuestionId = q2, Answer = "Two" },
                new CreateOrEditEmployeeSurveyDetailDto { QuestionId = q1, Answer = "One" }
            }
        });

        var id = Context.EmployeeSurveys.Single().Id;
        var output = await service.GetEmployeeSurveyForEdit(new EntityDto(id));

        output.EmployeeSurvey.Answers.Select(a => a.Answer).ShouldBe(new[] { "One", "Two" });
    }

    [Fact]
    public async Task Should_Update_Add_And_Remove_Answers_On_Edit()
    {
        var employeeId = CreateEmployee();
        var surveyId = CreateSurvey();
        var q1 = CreateQuestion(surveyId, 1, "First");
        var q2 = CreateQuestion(surveyId, 2, "Second");
        var q3 = CreateQuestion(surveyId, 3, "Third");
        var service = CreateAppService();
        await service.CreateOrEdit(new CreateOrEditEmployeeSurveyDto
        {
            EmployeeId = employeeId,
            SurveyId = surveyId,
            Answers = new List<CreateOrEditEmployeeSurveyDetailDto>
            {
                new CreateOrEditEmployeeSurveyDetailDto { QuestionId = q1, Answer = "One" },
                new CreateOrEditEmployeeSurveyDetailDto { QuestionId = q2, Answer = "Two" }
            }
        });

        var edit = (await service.GetEmployeeSurveyForEdit(new EntityDto(Context.EmployeeSurveys.Single().Id))).EmployeeSurvey;
        edit.Answers.RemoveAll(a => a.QuestionId == q2);
        edit.Answers[0].Answer = "Changed";
        edit.Answers.Add(new CreateOrEditEmployeeSurveyDetailDto { QuestionId = q3, Answer = "Three" });

        await service.CreateOrEdit(edit);

        var stored = Context.EmployeeSurveyDetails.OrderBy(d => d.QuestionId).ToList();
        stored.Select(d => d.Answer).ShouldBe(new[] { "Changed", "Three" });
    }

    [Fact]
    public async Task Should_Throw_When_Answer_Has_No_Question()
    {
        var employeeId = CreateEmployee();
        var surveyId = CreateSurvey();
        var service = CreateAppService();

        await Should.ThrowAsync<UserFriendlyException>(() => service.CreateOrEdit(new CreateOrEditEmployeeSurveyDto
        {
            EmployeeId = employeeId,
            SurveyId = surveyId,
            Answers = new List<CreateOrEditEmployeeSurveyDetailDto>
            {
                new CreateOrEditEmployeeSurveyDetailDto { Answer = "Orphan" }
            }
        }));
    }

    [Fact]
    public async Task Should_Delete_Answers_With_The_Employee_Survey()
    {
        var employeeId = CreateEmployee();
        var surveyId = CreateSurvey();
        var q1 = CreateQuestion(surveyId, 1, "First");
        var service = CreateAppService();
        await service.CreateOrEdit(new CreateOrEditEmployeeSurveyDto
        {
            EmployeeId = employeeId,
            SurveyId = surveyId,
            Answers = new List<CreateOrEditEmployeeSurveyDetailDto>
            {
                new CreateOrEditEmployeeSurveyDetailDto { QuestionId = q1, Answer = "One" }
            }
        });

        await service.Delete(new EntityDto(Context.EmployeeSurveys.Single().Id));

        Context.EmployeeSurveys.Count().ShouldBe(0);
        Context.EmployeeSurveyDetails.Count().ShouldBe(0);
    }
}
