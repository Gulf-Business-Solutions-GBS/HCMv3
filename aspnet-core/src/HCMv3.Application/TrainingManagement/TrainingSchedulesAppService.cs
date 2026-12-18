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
using HCMv3.TrainingManagement.Dto;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.TrainingManagement;

/// <summary>
/// Application service for <see cref="TrainingSchedule"/> (ported from legacy XAF
/// <c>HCM10.Module.BusinessObjects.TrainingManagement.TrainingSchedule</c>). Legacy <c>PerformValidation</c>
/// parity (auto Code, duplicate Code/Name checks, TrainingCourse required, EndDate &gt;= StartDate) is
/// ported here. As in legacy, the aggregated <see cref="TrainingAttendance"/> rows are edited in the
/// schedule's own screen and saved with it (insert/update/delete sync), each checked with the legacy
/// <c>TrainingAttendance.PerformValidation</c> rules; deleting a schedule deletes its attendance.
/// </summary>
[AbpAuthorize(AppPermissions.Pages_TrainingManagement_TrainingSchedules)]
public class TrainingSchedulesAppService : HCMv3AppServiceBase, ITrainingSchedulesAppService
{
    private readonly IRepository<TrainingSchedule> _trainingScheduleRepository;
    private readonly IRepository<TrainingAttendance> _trainingAttendanceRepository;

    public TrainingSchedulesAppService(
        IRepository<TrainingSchedule> trainingScheduleRepository,
        IRepository<TrainingAttendance> trainingAttendanceRepository)
    {
        _trainingScheduleRepository = trainingScheduleRepository;
        _trainingAttendanceRepository = trainingAttendanceRepository;
    }

    [HttpPost]
    public async Task<PagedResultDto<TrainingScheduleDto>> GetAll(GetAllTrainingSchedulesInput input)
    {
        input.Normalize();

        var query = _trainingScheduleRepository.GetAll()
            .Include(s => s.TrainingCourse)
            .WhereIf(!input.Filter.IsNullOrWhiteSpace(), s =>
                s.Code.Contains(input.Filter) ||
                s.NameEn.Contains(input.Filter) ||
                s.NameAr.Contains(input.Filter))
            .WhereIf(input.TrainingCourseId.HasValue, s => s.TrainingCourseId == input.TrainingCourseId);

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(input.Sorting)
            .PageBy(input)
            .ToListAsync();

        return new PagedResultDto<TrainingScheduleDto>(
            totalCount,
            items.Select(ToDto).ToList());
    }

    public async Task<GetTrainingScheduleForEditOutput> GetTrainingScheduleForEdit(EntityDto input)
    {
        var entity = await _trainingScheduleRepository.GetAsync(input.Id);

        var attendances = await _trainingAttendanceRepository.GetAll()
            .Include(a => a.Employee)
            .Where(a => a.TrainingScheduleId == entity.Id)
            .OrderBy(a => a.DayDate)
            .ThenBy(a => a.Employee.Code)
            .ThenBy(a => a.Id)
            .ToListAsync();

        var dto = ToCreateOrEditDto(entity);
        dto.TrainingAttendances = attendances.Select(a => new TrainingScheduleAttendanceLineDto
        {
            Id = a.Id,
            EmployeeId = a.EmployeeId,
            EmployeeCode = a.Employee?.Code,
            EmployeeFullNameEn = a.Employee?.FullNameEn,
            DayDate = a.DayDate,
            Attendance = a.Attendance
        }).ToList();

        return new GetTrainingScheduleForEditOutput
        {
            TrainingSchedule = dto
        };
    }

    public async Task CreateOrEdit(CreateOrEditTrainingScheduleDto input)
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

    [AbpAuthorize(AppPermissions.Pages_TrainingManagement_TrainingSchedules_Delete)]
    public async Task Delete(EntityDto input)
    {
        // Legacy [Aggregated]: the attendance rows go with their schedule.
        await _trainingAttendanceRepository.DeleteAsync(a => a.TrainingScheduleId == input.Id);
        await _trainingScheduleRepository.DeleteAsync(input.Id);
    }

    [AbpAuthorize(AppPermissions.Pages_TrainingManagement_TrainingSchedules_Create)]
    protected virtual async Task CreateAsync(CreateOrEditTrainingScheduleDto input)
    {
        var entity = MapToEntity(input, new TrainingSchedule());
        entity.TenantId = AbpSession.TenantId ?? 0;

        var lines = input.TrainingAttendances ?? new List<TrainingScheduleAttendanceLineDto>();

        await AssignCodeIfEmptyAsync(entity);
        await ValidateAsync(entity);
        ValidateAttendances(entity, lines);

        var id = await _trainingScheduleRepository.InsertAndGetIdAsync(entity);
        await SaveAttendancesAsync(id, lines, new List<TrainingAttendance>());
    }

    [AbpAuthorize(AppPermissions.Pages_TrainingManagement_TrainingSchedules_Edit)]
    protected virtual async Task UpdateAsync(CreateOrEditTrainingScheduleDto input)
    {
        var entity = await _trainingScheduleRepository.GetAsync(input.Id.Value);
        entity = MapToEntity(input, entity);

        var lines = input.TrainingAttendances ?? new List<TrainingScheduleAttendanceLineDto>();

        await AssignCodeIfEmptyAsync(entity);
        await ValidateAsync(entity);
        ValidateAttendances(entity, lines);

        await _trainingScheduleRepository.UpdateAsync(entity);

        var existing = await _trainingAttendanceRepository.GetAll()
            .Where(a => a.TrainingScheduleId == entity.Id)
            .ToListAsync();
        await SaveAttendancesAsync(entity.Id, lines, existing);
    }

    /// <summary>
    /// Legacy <c>GetMaxCode</c> parity: when Code is blank, assign (max existing numeric code) + 1.
    /// </summary>
    private async Task AssignCodeIfEmptyAsync(TrainingSchedule entity)
    {
        if (!entity.Code.IsNullOrWhiteSpace())
        {
            return;
        }

        var numericCodes = await _trainingScheduleRepository.GetAll()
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
    /// Legacy <c>PerformValidation</c> parity: unique Code and unique NameEn/NameAr, and EndDate must not be
    /// earlier than StartDate.
    /// </summary>
    private async Task ValidateAsync(TrainingSchedule entity)
    {
        var duplicateCode = await _trainingScheduleRepository.GetAll()
            .AnyAsync(s => s.Id != entity.Id && s.Code == entity.Code);
        if (duplicateCode)
        {
            throw new UserFriendlyException(L("DuplicateCodeFound"));
        }

        var duplicateName = await _trainingScheduleRepository.GetAll()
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
    /// Legacy <c>TrainingAttendance.PerformValidation</c> for every grid row: Employee required, DayDate
    /// within the schedule's StartDate..EndDate, and no two rows for the same Employee and DayDate. The grid
    /// holds all of the schedule's rows, so checking the list covers the database too.
    /// </summary>
    private void ValidateAttendances(TrainingSchedule schedule, List<TrainingScheduleAttendanceLineDto> lines)
    {
        var seen = new HashSet<(int EmployeeId, System.DateTime DayDate)>();

        foreach (var line in lines)
        {
            if (line.EmployeeId <= 0)
            {
                throw new UserFriendlyException(L("EmployeeIsRequired"));
            }

            if (line.DayDate.Date < schedule.StartDate.Date || line.DayDate.Date > schedule.EndDate.Date)
            {
                throw new UserFriendlyException(L(
                    "DayDateMustBeWithinTrainingScheduleRange",
                    schedule.StartDate.ToString("dd/MM/yyyy"),
                    schedule.EndDate.ToString("dd/MM/yyyy")));
            }

            if (!seen.Add((line.EmployeeId, line.DayDate.Date)))
            {
                throw new UserFriendlyException(L("TrainingAttendanceAlreadyExists"));
            }
        }
    }

    /// <summary>Inserts new rows, updates kept rows and deletes rows dropped from the grid.</summary>
    private async Task SaveAttendancesAsync(
        int trainingScheduleId,
        List<TrainingScheduleAttendanceLineDto> lines,
        List<TrainingAttendance> existing)
    {
        var keptIds = lines.Where(l => l.Id.HasValue).Select(l => l.Id.Value).ToHashSet();

        foreach (var removed in existing.Where(e => !keptIds.Contains(e.Id)))
        {
            await _trainingAttendanceRepository.DeleteAsync(removed);
        }

        foreach (var line in lines)
        {
            var row = line.Id.HasValue ? existing.FirstOrDefault(e => e.Id == line.Id.Value) : null;
            if (row == null)
            {
                row = new TrainingAttendance
                {
                    TenantId = AbpSession.TenantId ?? 0,
                    TrainingScheduleId = trainingScheduleId
                };
                MapAttendance(line, row);
                await _trainingAttendanceRepository.InsertAsync(row);
            }
            else
            {
                MapAttendance(line, row);
                await _trainingAttendanceRepository.UpdateAsync(row);
            }
        }
    }

    private static void MapAttendance(TrainingScheduleAttendanceLineDto line, TrainingAttendance row)
    {
        row.EmployeeId = line.EmployeeId;
        row.DayDate = line.DayDate.Date;
        row.Attendance = line.Attendance;
    }

    private static TrainingSchedule MapToEntity(CreateOrEditTrainingScheduleDto input, TrainingSchedule entity)
    {
        entity.Code = input.Code;
        entity.NameEn = input.NameEn;
        entity.NameAr = input.NameAr;
        entity.TrainingCourseId = input.TrainingCourseId;
        entity.StartDate = input.StartDate;
        entity.EndDate = input.EndDate;
        entity.Unit = input.Unit;
        entity.Number = input.Number;

        return entity;
    }

    private static TrainingScheduleDto ToDto(TrainingSchedule entity)
    {
        return new TrainingScheduleDto
        {
            Id = entity.Id,
            Code = entity.Code,
            NameEn = entity.NameEn,
            NameAr = entity.NameAr,
            TrainingCourseId = entity.TrainingCourseId,
            TrainingCourseNameEn = entity.TrainingCourse?.NameEn,
            StartDate = entity.StartDate,
            EndDate = entity.EndDate,
            Unit = entity.Unit,
            Number = entity.Number
        };
    }

    private static CreateOrEditTrainingScheduleDto ToCreateOrEditDto(TrainingSchedule entity)
    {
        return new CreateOrEditTrainingScheduleDto
        {
            Id = entity.Id,
            Code = entity.Code,
            NameEn = entity.NameEn,
            NameAr = entity.NameAr,
            TrainingCourseId = entity.TrainingCourseId,
            StartDate = entity.StartDate,
            EndDate = entity.EndDate,
            Unit = entity.Unit,
            Number = entity.Number
        };
    }
}
