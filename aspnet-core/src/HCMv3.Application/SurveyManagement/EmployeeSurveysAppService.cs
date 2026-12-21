using System.Collections.Generic;
using System.Linq;
using System.Linq.Dynamic.Core;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Authorization;
using Abp.Domain.Repositories;
using Abp.Linq.Extensions;
using Abp.UI;
using HCMv3.Authorization;
using HCMv3.SurveyManagement.Dto;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.SurveyManagement;

/// <summary>
/// Application service for <see cref="EmployeeSurvey"/> (ported from legacy XAF
/// <c>HCM10.Module.BusinessObjects.SurveyManagement.EmployeeSurvey</c>). Legacy <c>PerformValidation</c>
/// (Employee and Survey both required) is already satisfied by the non-nullable FK ints on the entity and
/// the <c>[Required]</c> attributes on <see cref="CreateOrEditEmployeeSurveyDto"/>. Its
/// <c>EmployeeSurveyDetail</c> aggregated child collection (the answers) is loaded, saved and deleted
/// together with the header here, as in legacy; <see cref="EmployeeSurveyDetailsAppService"/> still serves
/// the standalone list.
/// </summary>
[AbpAuthorize(AppPermissions.Pages_SurveyManagement_EmployeeSurveys)]
public class EmployeeSurveysAppService : HCMv3AppServiceBase, IEmployeeSurveysAppService
{
    private readonly IRepository<EmployeeSurvey> _employeeSurveyRepository;
    private readonly IRepository<EmployeeSurveyDetail> _employeeSurveyDetailRepository;
    private readonly IRepository<SurveyDetail> _surveyDetailRepository;

    public EmployeeSurveysAppService(
        IRepository<EmployeeSurvey> employeeSurveyRepository,
        IRepository<EmployeeSurveyDetail> employeeSurveyDetailRepository,
        IRepository<SurveyDetail> surveyDetailRepository)
    {
        _employeeSurveyRepository = employeeSurveyRepository;
        _employeeSurveyDetailRepository = employeeSurveyDetailRepository;
        _surveyDetailRepository = surveyDetailRepository;
    }

    [HttpPost]
    public async Task<PagedResultDto<EmployeeSurveyDto>> GetAll(GetAllEmployeeSurveysInput input)
    {
        input.Normalize();

        var query = _employeeSurveyRepository.GetAll()
            .Include(es => es.Employee)
            .Include(es => es.Survey)
            .WhereIf(input.EmployeeId.HasValue, es => es.EmployeeId == input.EmployeeId)
            .WhereIf(input.SurveyId.HasValue, es => es.SurveyId == input.SurveyId);

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(input.Sorting)
            .PageBy(input)
            .ToListAsync();

        return new PagedResultDto<EmployeeSurveyDto>(
            totalCount,
            items.Select(ToDto).ToList());
    }

    public async Task<GetEmployeeSurveyForEditOutput> GetEmployeeSurveyForEdit(EntityDto input)
    {
        var entity = await _employeeSurveyRepository.GetAsync(input.Id);

        var dto = ToCreateOrEditDto(entity);
        var answers = await _employeeSurveyDetailRepository.GetAll()
            .Where(d => d.EmployeeSurveyId == entity.Id)
            .OrderBy(d => d.Question.OrderNo)
            .ThenBy(d => d.Id)
            .ToListAsync();
        dto.Answers = answers.Select(ToAnswerDto).ToList();

        return new GetEmployeeSurveyForEditOutput
        {
            EmployeeSurvey = dto
        };
    }

    /// <summary>The questions of one survey, in OrderNo order, for the answers grid's Question column.</summary>
    public async Task<List<SurveyDetailDto>> GetSurveyQuestions(EntityDto input)
    {
        var questions = await _surveyDetailRepository.GetAll()
            .Where(d => d.SurveyId == input.Id)
            .OrderBy(d => d.OrderNo)
            .ThenBy(d => d.Id)
            .ToListAsync();

        return questions.Select(d => new SurveyDetailDto
        {
            Id = d.Id,
            SurveyId = d.SurveyId,
            OrderNo = d.OrderNo,
            Question = d.Question,
            QuestionType = d.QuestionType,
            Options = d.Options
        }).ToList();
    }

    public async Task CreateOrEdit(CreateOrEditEmployeeSurveyDto input)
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

    [AbpAuthorize(AppPermissions.Pages_SurveyManagement_EmployeeSurveys_Delete)]
    public async Task Delete(EntityDto input)
    {
        // Legacy parity: EmployeeSurveyDetail is an aggregated collection, so its rows go with the header.
        var answerIds = await _employeeSurveyDetailRepository.GetAll()
            .Where(d => d.EmployeeSurveyId == input.Id)
            .Select(d => d.Id)
            .ToListAsync();
        foreach (var answerId in answerIds)
        {
            await _employeeSurveyDetailRepository.DeleteAsync(answerId);
        }

        await _employeeSurveyRepository.DeleteAsync(input.Id);
    }

    [AbpAuthorize(AppPermissions.Pages_SurveyManagement_EmployeeSurveys_Create)]
    protected virtual async Task CreateAsync(CreateOrEditEmployeeSurveyDto input)
    {
        var entity = MapToEntity(input, new EmployeeSurvey());
        entity.TenantId = AbpSession.TenantId ?? 0;

        ValidateAnswers(input.Answers);

        await _employeeSurveyRepository.InsertAsync(entity);
        await SaveAnswersAsync(entity, input.Answers);
    }

    [AbpAuthorize(AppPermissions.Pages_SurveyManagement_EmployeeSurveys_Edit)]
    protected virtual async Task UpdateAsync(CreateOrEditEmployeeSurveyDto input)
    {
        var entity = await _employeeSurveyRepository.GetAsync(input.Id.Value);
        entity = MapToEntity(input, entity);

        ValidateAnswers(input.Answers);

        await _employeeSurveyRepository.UpdateAsync(entity);
        await SaveAnswersAsync(entity, input.Answers);
    }

    /// <summary>
    /// Legacy <c>EmployeeSurveyDetail.PerformValidation</c> parity for the rows sent with the header:
    /// Question can't be blank.
    /// </summary>
    private void ValidateAnswers(List<CreateOrEditEmployeeSurveyDetailDto> answers)
    {
        if (answers == null)
        {
            return;
        }

        if (answers.Any(a => a.QuestionId <= 0))
        {
            throw new UserFriendlyException(L("QuestionCannotBeBlank"));
        }
    }

    /// <summary>
    /// Brings the stored answers in line with the rows sent with the header. <c>null</c> means the caller
    /// did not send the list, so the stored rows are left alone.
    /// </summary>
    private async Task SaveAnswersAsync(EmployeeSurvey entity, List<CreateOrEditEmployeeSurveyDetailDto> answers)
    {
        if (answers == null)
        {
            return;
        }

        var existing = entity.Id == 0
            ? new List<EmployeeSurveyDetail>()
            : await _employeeSurveyDetailRepository.GetAll()
                .Where(d => d.EmployeeSurveyId == entity.Id)
                .ToListAsync();

        var keptIds = answers.Where(a => a.Id.HasValue).Select(a => a.Id.Value).ToHashSet();
        foreach (var removed in existing.Where(d => !keptIds.Contains(d.Id)))
        {
            await _employeeSurveyDetailRepository.DeleteAsync(removed.Id);
        }

        foreach (var answer in answers)
        {
            var row = answer.Id.HasValue ? existing.FirstOrDefault(d => d.Id == answer.Id.Value) : null;
            var isNew = row == null;
            if (isNew)
            {
                // The navigation, not the id: a new header has no id until the unit of work saves.
                row = new EmployeeSurveyDetail { TenantId = entity.TenantId, EmployeeSurvey = entity };
            }

            row.QuestionId = answer.QuestionId;
            row.Answer = answer.Answer;

            if (isNew)
            {
                await _employeeSurveyDetailRepository.InsertAsync(row);
            }
            else
            {
                await _employeeSurveyDetailRepository.UpdateAsync(row);
            }
        }
    }

    private static EmployeeSurvey MapToEntity(CreateOrEditEmployeeSurveyDto input, EmployeeSurvey entity)
    {
        entity.EmployeeId = input.EmployeeId;
        entity.SurveyId = input.SurveyId;

        return entity;
    }

    private static EmployeeSurveyDto ToDto(EmployeeSurvey entity)
    {
        return new EmployeeSurveyDto
        {
            Id = entity.Id,
            EmployeeId = entity.EmployeeId,
            EmployeeCode = entity.Employee?.Code,
            EmployeeName = entity.Employee?.FullNameEn,
            SurveyId = entity.SurveyId,
            SurveyNameEn = entity.Survey?.NameEn
        };
    }

    private static CreateOrEditEmployeeSurveyDetailDto ToAnswerDto(EmployeeSurveyDetail entity)
    {
        return new CreateOrEditEmployeeSurveyDetailDto
        {
            Id = entity.Id,
            EmployeeSurveyId = entity.EmployeeSurveyId,
            QuestionId = entity.QuestionId,
            Answer = entity.Answer
        };
    }

    private static CreateOrEditEmployeeSurveyDto ToCreateOrEditDto(EmployeeSurvey entity)
    {
        return new CreateOrEditEmployeeSurveyDto
        {
            Id = entity.Id,
            EmployeeId = entity.EmployeeId,
            SurveyId = entity.SurveyId
        };
    }
}
