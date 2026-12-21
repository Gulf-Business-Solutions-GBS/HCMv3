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
public class SurveysAppService_Tests : SurveyManagementAppServiceTestBase
{
    private SurveysAppService CreateAppService()
    {
        return CreateService(() => new SurveysAppService(
            FakeRepository.For<Survey>(Context),
            FakeRepository.For<SurveyDetail>(Context)));
    }

    [Fact]
    public async Task Should_Create_And_Retrieve_Survey()
    {
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditSurveyDto
        {
            NameEn = "Employee Satisfaction 2026",
            NameAr = "استبيان رضا الموظفين 2026",
            StartDate = new DateTime(2026, 1, 1),
            EndDate = new DateTime(2026, 1, 31)
        });

        var result = await service.GetAll(new GetAllSurveysInput());
        result.TotalCount.ShouldBe(1);
        result.Items[0].NameEn.ShouldBe("Employee Satisfaction 2026");
        result.Items[0].Code.ShouldNotBeNullOrEmpty();
    }

    [Fact]
    public async Task Should_Throw_When_NameEn_Duplicate()
    {
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditSurveyDto
        {
            NameEn = "Survey A",
            NameAr = "A",
            StartDate = new DateTime(2026, 1, 1),
            EndDate = new DateTime(2026, 1, 31)
        });

        await Should.ThrowAsync<UserFriendlyException>(() =>
            service.CreateOrEdit(new CreateOrEditSurveyDto
            {
                NameEn = "Survey A",
                NameAr = "B",
                StartDate = new DateTime(2026, 1, 1),
                EndDate = new DateTime(2026, 1, 31)
            }));
    }

    [Fact]
    public async Task Should_Throw_When_EndDate_Before_StartDate()
    {
        var service = CreateAppService();

        await Should.ThrowAsync<UserFriendlyException>(() =>
            service.CreateOrEdit(new CreateOrEditSurveyDto
            {
                NameEn = "Survey B",
                NameAr = "B",
                StartDate = new DateTime(2026, 2, 1),
                EndDate = new DateTime(2026, 1, 1)
            }));
    }

    private static CreateOrEditSurveyDto NewSurvey(params CreateOrEditSurveyDetailDto[] questions)
    {
        return new CreateOrEditSurveyDto
        {
            NameEn = "Survey Q",
            NameAr = "Q",
            StartDate = new DateTime(2026, 1, 1),
            EndDate = new DateTime(2026, 1, 31),
            Questions = questions.ToList()
        };
    }

    [Fact]
    public async Task Should_Save_Questions_With_The_Survey_And_Number_Them()
    {
        var service = CreateAppService();

        await service.CreateOrEdit(NewSurvey(
            new CreateOrEditSurveyDetailDto { Question = "First", QuestionType = QuestionType.TextBox },
            new CreateOrEditSurveyDetailDto { Question = "Second", QuestionType = QuestionType.RadioList, Options = "A;B" }));

        var surveyId = Context.Surveys.Single().Id;
        var output = await service.GetSurveyForEdit(new EntityDto(surveyId));

        output.Survey.Questions.Count.ShouldBe(2);
        output.Survey.Questions[0].Question.ShouldBe("First");
        output.Survey.Questions[0].OrderNo.ShouldBe(1);
        output.Survey.Questions[1].Question.ShouldBe("Second");
        output.Survey.Questions[1].OrderNo.ShouldBe(2);
        output.Survey.Questions[1].Options.ShouldBe("A;B");
    }

    [Fact]
    public async Task Should_Give_A_New_Question_The_Highest_OrderNo_Plus_One()
    {
        var service = CreateAppService();

        await service.CreateOrEdit(NewSurvey(
            new CreateOrEditSurveyDetailDto { OrderNo = 5, Question = "Five", QuestionType = QuestionType.TextBox },
            new CreateOrEditSurveyDetailDto { Question = "Next", QuestionType = QuestionType.TextBox }));

        Context.SurveyDetails.Single(d => d.Question == "Next").OrderNo.ShouldBe(6);
    }

    [Fact]
    public async Task Should_Update_Add_And_Remove_Questions_On_Edit()
    {
        var service = CreateAppService();
        await service.CreateOrEdit(NewSurvey(
            new CreateOrEditSurveyDetailDto { Question = "Keep", QuestionType = QuestionType.TextBox },
            new CreateOrEditSurveyDetailDto { Question = "Drop", QuestionType = QuestionType.TextBox }));

        var surveyId = Context.Surveys.Single().Id;
        var edit = (await service.GetSurveyForEdit(new EntityDto(surveyId))).Survey;
        edit.Questions.RemoveAll(q => q.Question == "Drop");
        edit.Questions[0].Question = "Kept";
        edit.Questions.Add(new CreateOrEditSurveyDetailDto { Question = "New", QuestionType = QuestionType.CheckboxList, Options = "X;Y" });

        await service.CreateOrEdit(edit);

        var stored = Context.SurveyDetails.OrderBy(d => d.OrderNo).ToList();
        stored.Select(d => d.Question).ShouldBe(new[] { "Kept", "New" });
        stored[1].OrderNo.ShouldBe(2);
    }

    [Fact]
    public async Task Should_Leave_Questions_Alone_When_The_List_Is_Not_Sent()
    {
        var service = CreateAppService();
        await service.CreateOrEdit(NewSurvey(
            new CreateOrEditSurveyDetailDto { Question = "Stay", QuestionType = QuestionType.TextBox }));

        var surveyId = Context.Surveys.Single().Id;
        var edit = (await service.GetSurveyForEdit(new EntityDto(surveyId))).Survey;
        edit.Questions = null;

        await service.CreateOrEdit(edit);

        Context.SurveyDetails.Count().ShouldBe(1);
    }

    [Fact]
    public async Task Should_Throw_When_Choice_Question_Has_No_Options()
    {
        var service = CreateAppService();

        await Should.ThrowAsync<UserFriendlyException>(() => service.CreateOrEdit(NewSurvey(
            new CreateOrEditSurveyDetailDto { Question = "Pick", QuestionType = QuestionType.RadioList })));
    }

    [Fact]
    public async Task Should_Throw_When_Question_Is_Blank()
    {
        var service = CreateAppService();

        await Should.ThrowAsync<UserFriendlyException>(() => service.CreateOrEdit(NewSurvey(
            new CreateOrEditSurveyDetailDto { Question = " ", QuestionType = QuestionType.TextBox })));
    }

    [Fact]
    public async Task Should_Delete_Questions_With_The_Survey()
    {
        var service = CreateAppService();
        await service.CreateOrEdit(NewSurvey(
            new CreateOrEditSurveyDetailDto { Question = "Gone", QuestionType = QuestionType.TextBox }));

        await service.Delete(new EntityDto(Context.Surveys.Single().Id));

        Context.Surveys.Count().ShouldBe(0);
        Context.SurveyDetails.Count().ShouldBe(0);
    }
}
