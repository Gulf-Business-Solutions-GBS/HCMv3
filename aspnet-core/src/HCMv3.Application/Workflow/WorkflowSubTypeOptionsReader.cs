using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;
using Abp.Dependency;
using Abp.Domain.Entities;
using Abp.Domain.Repositories;
using HCMv3.Workflow.Dto;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.Workflow;

/// <summary>
/// Reads the rows of a sub type source (<see cref="WorkflowSubTypeSources"/>) -- the absence types for leave,
/// the document types for documents -- as id/code/name options. Shared by the transaction type setup and
/// the workflow group detail screen, which both let a routing line name "Sick Leave" instead of an id.
/// </summary>
internal static class WorkflowSubTypeOptionsReader
{
    /// <param name="iocResolver">Resolves the repository of whichever table the source names.</param>
    /// <param name="source">One of <see cref="WorkflowSubTypeSources"/>; anything else gives no rows.</param>
    /// <param name="flagFilter">
    /// Optional "boolean column must equal value" restriction, e.g. (IsActive, true) for leave types.
    /// </param>
    public static async Task<List<WorkflowSubTypeOptionDto>> ReadAsync(
        IIocResolver iocResolver, string source, (string Property, bool Value)? flagFilter = null)
    {
        return source switch
        {
            WorkflowSubTypeSources.AbsenceType => await OptionsOf<HCMv3.PayrollManagement.AbsenceType>(iocResolver, flagFilter),
            WorkflowSubTypeSources.AttendanceType => await OptionsOf<HCMv3.PayrollManagement.AttendanceType>(iocResolver, flagFilter),
            WorkflowSubTypeSources.ClearanceRequestType => await OptionsOf<HCMv3.GeneralMasterInfo.ClearanceRequestType>(iocResolver, flagFilter),
            WorkflowSubTypeSources.DisciplinaryType => await OptionsOf<HCMv3.GeneralMasterInfo.DisciplinaryType>(iocResolver, flagFilter),
            WorkflowSubTypeSources.DocumentType => await OptionsOf<HCMv3.GeneralMasterInfo.DocumentType>(iocResolver, flagFilter),
            WorkflowSubTypeSources.Duty => await OptionsOf<HCMv3.TimeManagement.Duty>(iocResolver, flagFilter),
            WorkflowSubTypeSources.FormType => await OptionsOf<HCMv3.PerformanceManagement.FormType>(iocResolver, flagFilter),
            WorkflowSubTypeSources.HRServiceType => await OptionsOf<HCMv3.GeneralMasterInfo.HRServiceType>(iocResolver, flagFilter),
            WorkflowSubTypeSources.ITServiceType => await OptionsOf<HCMv3.GeneralMasterInfo.ITServiceType>(iocResolver, flagFilter),
            WorkflowSubTypeSources.LoanType => await OptionsOf<HCMv3.GeneralMasterInfo.LoanType>(iocResolver, flagFilter),
            WorkflowSubTypeSources.PersonalAction => await OptionsOf<HCMv3.GeneralMasterInfo.PersonalAction>(iocResolver, flagFilter),
            WorkflowSubTypeSources.TransType => await OptionsOf<HCMv3.TimeManagement.TransType>(iocResolver, flagFilter),
            WorkflowSubTypeSources.TravelType => await OptionsOf<HCMv3.TravelManagement.TravelType>(iocResolver, flagFilter),
            _ => new List<WorkflowSubTypeOptionDto>()
        };
    }

    /// <summary>
    /// Id, Code and names of any sub type table. Every source has those columns but they share no
    /// interface, so the projection is built from the property names instead of being written thirteen times.
    /// </summary>
    private static async Task<List<WorkflowSubTypeOptionDto>> OptionsOf<T>(
        IIocResolver iocResolver, (string Property, bool Value)? flagFilter)
        where T : class, IEntity<int>
    {
        var repository = iocResolver.Resolve<IRepository<T>>();

        try
        {
            var row = Expression.Parameter(typeof(T), "row");
            var dto = typeof(WorkflowSubTypeOptionDto);
            var projection = Expression.Lambda<Func<T, WorkflowSubTypeOptionDto>>(
                Expression.MemberInit(
                    Expression.New(dto),
                    Expression.Bind(dto.GetProperty(nameof(WorkflowSubTypeOptionDto.Id))!, Expression.Property(row, "Id")),
                    Expression.Bind(dto.GetProperty(nameof(WorkflowSubTypeOptionDto.Code))!, Expression.Property(row, "Code")),
                    Expression.Bind(dto.GetProperty(nameof(WorkflowSubTypeOptionDto.NameEn))!, Expression.Property(row, "NameEn")),
                    Expression.Bind(dto.GetProperty(nameof(WorkflowSubTypeOptionDto.NameAr))!, Expression.Property(row, "NameAr"))),
                row);

            var query = repository.GetAll();

            if (flagFilter.HasValue && typeof(T).GetProperty(flagFilter.Value.Property)?.PropertyType == typeof(bool))
            {
                query = query.Where(Expression.Lambda<Func<T, bool>>(
                    Expression.Equal(
                        Expression.Property(row, flagFilter.Value.Property),
                        Expression.Constant(flagFilter.Value.Value)),
                    row));
            }

            return await query
                .Select(projection)
                .OrderBy(o => o.NameEn)
                .ToListAsync();
        }
        finally
        {
            iocResolver.Release(repository);
        }
    }
}
