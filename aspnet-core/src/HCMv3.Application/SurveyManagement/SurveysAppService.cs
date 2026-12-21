using System.Collections.Generic;
using System.Linq;
using System.Linq.Dynamic.Core;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Authorization;
using Abp.Domain.Repositories;
using Abp.Extensions;
using Abp.Linq.Extensions;
using Abp.UI;
using HCMv3.Authorization;
using HCMv3.SurveyManagement.Dto;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.SurveyManagement;

/// <summary>
/// Application service for <see cref="Survey"/> (ported from legacy XAF
/// <c>HCM10.Module.BusinessObjects.SurveyManagement.Survey</c>). Legacy <c>PerformValidation</c> parity
/// (auto Code, duplicate Code/Name checks, StartDate/EndDate required, EndDate &gt;= StartDate) is ported
/// here, same pattern as <c>ProjectManagement.ProjectsAppService</c> -- not reused directly because
/// <see cref="Survey"/> lacks a type FK and adds the EndDate&gt;=StartDate rule that Project does not have.
/// Its <c>SurveyDetail</c> aggregated child collection (the questions) is loaded, saved and deleted together
/// with the survey here, as in legacy; <see cref="SurveyDetailsAppService"/> still serves the standalone
/// list.
/// </summary>
[AbpAuthorize(AppPermissions.Pages_SurveyManagement_Surveys)]
public class SurveysAppService : HCMv3AppServiceBase, ISurveysAppService
{
    private readonly IRepository<Survey> _surveyRepository;
    private readonly IRepository<SurveyDetail> _surveyDetailRepository;

    public SurveysAppService(
        IRepository<Survey> surveyRepository,
        IRepository<SurveyDetail> surveyDetailRepository)
    {
        _surveyRepository = surveyRepository;
        _surveyDetailRepository = surveyDetailRepository;
    }

    [HttpPost]
    public async Task<PagedResultDto<SurveyDto>> GetAll(GetAllSurveysInput input)
    {
        input.Normalize();

        var query = _surveyRepository.GetAll()
            .WhereIf(!input.Filter.IsNullOrWhiteSpace(), s =>
                s.Code.Contains(input.Filter) ||
                s.NameEn.Contains(input.Filter) ||
                s.NameAr.Contains(input.Filter));

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(input.Sorting)
            .PageBy(input)
            .ToListAsync();

        return new PagedResultDto<SurveyDto>(
            totalCount,
            items.Select(ToDto).ToList());
    }

    public async Task<GetSurveyForEditOutput> GetSurveyForEdit(EntityDto input)
    {
        var entity = await _surveyRepository.GetAsync(input.Id);

        var dto = ToCreateOrEditDto(entity);
        var questions = await _surveyDetailRepository.GetAll()
            .Where(d => d.SurveyId == entity.Id)
            .OrderBy(d => d.OrderNo)
            .ThenBy(d => d.Id)
            .ToListAsync();
        dto.Questions = questions.Select(ToQuestionDto).ToList();

        return new GetSurveyForEditOutput
        {
            Survey = dto
        };
    }

    public async Task CreateOrEdit(CreateOrEditSurveyDto input)
    {
        if (input.Id.HasValue)
        {
            await UpdateAsync(input);
        }
        else
        {
            await CreateAsync(input);
        }
    }

    [AbpAuthorize(AppPermissions.Pages_SurveyManagement_Surveys_Delete)]
    public async Task Delete(EntityDto input)
    {
        // Legacy parity: SurveyDetail is an aggregated collection, so its rows go with the survey.
        var questionIds = await _surveyDetailRepository.GetAll()
            .Where(d => d.SurveyId == input.Id)
            .Select(d => d.Id)
            .ToListAsync();
        foreach (var questionId in questionIds)
        {
            await _surveyDetailRepository.DeleteAsync(questionId);
        }

        await _surveyRepository.DeleteAsync(input.Id);
    }

    [AbpAuthorize(AppPermissions.Pages_SurveyManagement_Surveys_Create)]
    protected virtual async Task CreateAsync(CreateOrEditSurveyDto input)
    {
        var entity = MapToEntity(input, new Survey());
        entity.TenantId = AbpSession.TenantId ?? 0;

        await AssignCodeIfEmptyAsync(entity);
        await ValidateAsync(entity);
        ValidateQuestions(input.Questions);

        await _surveyRepository.InsertAsync(entity);
        await SaveQuestionsAsync(entity, input.Questions);
    }

    [AbpAuthorize(AppPermissions.Pages_SurveyManagement_Surveys_Edit)]
    protected virtual async Task UpdateAsync(CreateOrEditSurveyDto input)
    {
        var entity = await _surveyRepository.GetAsync(input.Id.Value);
        entity = MapToEntity(input, entity);

        await AssignCodeIfEmptyAsync(entity);
        await ValidateAsync(entity);
        ValidateQuestions(input.Questions);

        await _surveyRepository.UpdateAsync(entity);
        await SaveQuestionsAsync(entity, input.Questions);
    }

    /// <summary>
    /// Legacy <c>GetMaxCode</c> parity: when Code is blank, assign (max existing numeric code) + 1.
    /// </summary>
    private async Task AssignCodeIfEmptyAsync(Survey entity)
    {
        if (!entity.Code.IsNullOrWhiteSpace())
        {
            return;
        }

        var numericCodes = await _surveyRepository.GetAll()
            .Where(s => s.Code != null && s.Code != "")
            .Select(s => s.Code)
            .ToListAsync();

        var maxCode = numericCodes
            .Select(c => int.TryParse(c, out var n) ? n : 0)
            .DefaultIfEmpty(0)
            .Max();

        entity.Code = (maxCode + 1).ToString();
    }

    /// <summary>
    /// Legacy <c>PerformValidation</c> parity: unique Code, unique NameEn/NameAr, and EndDate must not be
    /// earlier than StartDate.
    /// </summary>
    private async Task ValidateAsync(Survey entity)
    {
        var duplicateCode = await _surveyRepository.GetAll()
            .AnyAsync(s => s.Id != entity.Id && s.Code == entity.Code);
        if (duplicateCode)
        {
            throw new UserFriendlyException(L("DuplicateCodeFound"));
        }

        var duplicateName = await _surveyRepository.GetAll()
            .AnyAsync(s => s.Id != entity.Id &&
                           (s.NameEn == entity.NameEn || s.NameAr == entity.NameAr));
        if (duplicateName)
        {
            throw new UserFriendlyException(L("NameAlreadyInUse"));
        }

        if (entity.EndDate.Date < entity.StartDate.Date)
        {
            throw new UserFriendlyException(L("EndDateCannotBeEarlierThanStartDate"));
        }
    }

    /// <summary>
    /// Legacy <c>SurveyDetail.PerformValidation</c> parity for the rows sent with the survey: Question
    /// required, Options required when QuestionType is RadioList/CheckboxList.
    /// </summary>
    private void ValidateQuestions(List<CreateOrEditSurveyDetailDto> questions)
    {
        if (questions == null)
        {
            return;
        }

        foreach (var question in questions)
        {
            if (question.Question.IsNullOrWhiteSpace())
            {
                throw new UserFriendlyException(L("QuestionCannotBeBlank"));
            }

            if ((question.QuestionType == QuestionType.RadioList || question.QuestionType == QuestionType.CheckboxList) &&
                question.Options.IsNullOrWhiteSpace())
            {
                throw new UserFriendlyException(L("OptionsRequiredForChoiceQuestion"));
            }
        }
    }

    /// <summary>
    /// Brings the stored questions in line with the rows sent with the survey. <c>null</c> means the caller
    /// did not send the list, so the stored rows are left alone. A row whose OrderNo is 0 takes the highest
    /// OrderNo among its siblings + 1 (legacy <c>SurveyDetail.PerformValidation</c>), rows being numbered in
    /// the order they were sent.
    /// </summary>
    private async Task SaveQuestionsAsync(Survey entity, List<CreateOrEditSurveyDetailDto> questions)
    {
        if (questions == null)
        {
            return;
        }

        var existing = entity.Id == 0
            ? new List<SurveyDetail>()
            : await _surveyDetailRepository.GetAll()
                .Where(d => d.SurveyId == entity.Id)
                .ToListAsync();

        var keptIds = questions.Where(q => q.Id.HasValue).Select(q => q.Id.Value).ToHashSet();
        foreach (var removed in existing.Where(d => !keptIds.Contains(d.Id)))
        {
            await _surveyDetailRepository.DeleteAsync(removed.Id);
        }

        var maxOrderNo = questions.Select(q => q.OrderNo).DefaultIfEmpty(0).Max();

        foreach (var question in questions)
        {
            var row = question.Id.HasValue ? existing.FirstOrDefault(d => d.Id == question.Id.Value) : null;
            var isNew = row == null;
            if (isNew)
            {
                // The navigation, not the id: a new survey has no id until the unit of work saves.
                row = new SurveyDetail { TenantId = entity.TenantId, Survey = entity };
            }

            row.OrderNo = question.OrderNo != 0 ? question.OrderNo : ++maxOrderNo;
            row.Question = question.Question;
            row.QuestionType = question.QuestionType;
            row.Options = question.Options;

            if (isNew)
            {
                await _surveyDetailRepository.InsertAsync(row);
            }
            else
            {
                await _surveyDetailRepository.UpdateAsync(row);
            }
        }
    }

    private static Survey MapToEntity(CreateOrEditSurveyDto input, Survey entity)
    {
        entity.Code = input.Code;
        entity.NameEn = input.NameEn;
        entity.NameAr = input.NameAr;
        entity.StartDate = input.StartDate;
        entity.EndDate = input.EndDate;

        return entity;
    }

    private static SurveyDto ToDto(Survey entity)
    {
        return new SurveyDto
        {
            Id = entity.Id,
            Code = entity.Code,
            NameEn = entity.NameEn,
            NameAr = entity.NameAr,
            StartDate = entity.StartDate,
            EndDate = entity.EndDate
        };
    }

    private static CreateOrEditSurveyDetailDto ToQuestionDto(SurveyDetail entity)
    {
        return new CreateOrEditSurveyDetailDto
        {
            Id = entity.Id,
            SurveyId = entity.SurveyId,
            OrderNo = entity.OrderNo,
            Question = entity.Question,
            QuestionType = entity.QuestionType,
            Options = entity.Options
        };
    }

    private static CreateOrEditSurveyDto ToCreateOrEditDto(Survey entity)
    {
        return new CreateOrEditSurveyDto
        {
            Id = entity.Id,
            Code = entity.Code,
            NameEn = entity.NameEn,
            NameAr = entity.NameAr,
            StartDate = entity.StartDate,
            EndDate = entity.EndDate
        };
    }
}
