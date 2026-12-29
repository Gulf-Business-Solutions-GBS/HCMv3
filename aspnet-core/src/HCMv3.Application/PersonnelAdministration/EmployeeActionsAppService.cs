using System.Linq;
using System.Linq.Dynamic.Core;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Authorization;
using Abp.Domain.Entities;
using Abp.Domain.Repositories;
using Abp.Linq.Extensions;
using Abp.UI;
using HCMv3.Authorization;
using HCMv3.PersonnelAdministration.Dto;
using HCMv3.PersonnelAdministration.Workflow;
using HCMv3.Workflow;
using HCMv3.Workflow.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.PersonnelAdministration;

/// <summary>
/// Application service for <see cref="EmployeeAction"/> (legacy LHRMS Employee Action and its
/// <c>EmployeeActionPopupController</c>).
///
/// <para>
/// An action is a header -- personal action, reason, effective date -- plus the "Action Data" its personal action
/// asks for: org assignment, basic pay, contract, manager, on hold, separation and full &amp; final payment. Each
/// of those is an ordinary record of its own kind, saved through its own service with this action's id on it;
/// <see cref="GetEmployeeActionData"/> tells the dialog which ones are asked for and which already exist.
/// </para>
///
/// <para>
/// Ported from legacy: <c>PerformValidation</c> (no two actions of the same personal action on the same date for
/// an employee) and <c>OnDeleting</c> (the records entered from the action go with it). The payroll-area-locked
/// check is not written here because it runs on every save of a payroll-sensitive record
/// (<c>PayrollLockEntityHook</c>). <c>CheckPersonalActionData</c> and <c>CheckPersonalActionDataDuplicate</c> are
/// never called in legacy and are not ported.
/// </para>
/// </summary>
[AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeActions)]
public class EmployeeActionsAppService : HCMv3AppServiceBase, IEmployeeActionsAppService
{
    private readonly IRepository<EmployeeAction> _repository;
    private readonly IRepository<EmployeeOrgAssignment> _orgAssignmentRepository;
    private readonly IRepository<EmployeeBasicPay> _basicPayRepository;
    private readonly IRepository<EmployeeContract> _contractRepository;
    private readonly IRepository<EmployeeManager> _managerRepository;
    private readonly IRepository<EmployeeOnHold> _onHoldRepository;
    private readonly IRepository<EmployeeSeparation> _separationRepository;
    private readonly IRepository<EmployeeFnFPayment> _fnfPaymentRepository;
    private readonly IEmployeeOrgAssignmentsAppService _orgAssignmentsAppService;
    private readonly IEmployeeBasicPaysAppService _basicPaysAppService;
    private readonly IEmployeeContractsAppService _contractsAppService;
    private readonly IEmployeeManagersAppService _managersAppService;
    private readonly IEmployeeOnHoldsAppService _onHoldsAppService;
    private readonly IEmployeeSeparationsAppService _separationsAppService;
    private readonly IEmployeeFnFPaymentsAppService _fnfPaymentsAppService;
    private readonly IAdminTransactionSubmitter _transactionSubmitter;

    public EmployeeActionsAppService(
        IRepository<EmployeeAction> repository,
        IRepository<EmployeeOrgAssignment> orgAssignmentRepository,
        IRepository<EmployeeBasicPay> basicPayRepository,
        IRepository<EmployeeContract> contractRepository,
        IRepository<EmployeeManager> managerRepository,
        IRepository<EmployeeOnHold> onHoldRepository,
        IRepository<EmployeeSeparation> separationRepository,
        IRepository<EmployeeFnFPayment> fnfPaymentRepository,
        IEmployeeOrgAssignmentsAppService orgAssignmentsAppService,
        IEmployeeBasicPaysAppService basicPaysAppService,
        IEmployeeContractsAppService contractsAppService,
        IEmployeeManagersAppService managersAppService,
        IEmployeeOnHoldsAppService onHoldsAppService,
        IEmployeeSeparationsAppService separationsAppService,
        IEmployeeFnFPaymentsAppService fnfPaymentsAppService,
        IAdminTransactionSubmitter transactionSubmitter)
    {
        _repository = repository;
        _orgAssignmentRepository = orgAssignmentRepository;
        _basicPayRepository = basicPayRepository;
        _contractRepository = contractRepository;
        _managerRepository = managerRepository;
        _onHoldRepository = onHoldRepository;
        _separationRepository = separationRepository;
        _fnfPaymentRepository = fnfPaymentRepository;
        _orgAssignmentsAppService = orgAssignmentsAppService;
        _basicPaysAppService = basicPaysAppService;
        _contractsAppService = contractsAppService;
        _managersAppService = managersAppService;
        _onHoldsAppService = onHoldsAppService;
        _separationsAppService = separationsAppService;
        _fnfPaymentsAppService = fnfPaymentsAppService;
        _transactionSubmitter = transactionSubmitter;
    }

    [HttpPost]
    public async Task<PagedResultDto<EmployeeActionDto>> GetAll(GetAllEmployeeActionsInput input)
    {
        input.Normalize();

        var query = _repository.GetAll()
            .Include(a => a.Employee)
            .Include(a => a.PersonalAction)
            .Include(a => a.ActionReason)
            .WhereIf(input.EmployeeId.HasValue, a => a.EmployeeId == input.EmployeeId.Value);

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(input.Sorting)
            .PageBy(input)
            .ToListAsync();

        return new PagedResultDto<EmployeeActionDto>(totalCount, items.Select(ToDto).ToList());
    }

    public async Task<GetEmployeeActionForEditOutput> GetEmployeeActionForEdit(EntityDto input)
    {
        var entity = await _repository.GetAsync(input.Id);

        return new GetEmployeeActionForEditOutput
        {
            EmployeeAction = new CreateOrEditEmployeeActionDto
            {
                Id = entity.Id,
                EmployeeId = entity.EmployeeId,
                PersonalActionId = entity.PersonalActionId,
                ActionReasonId = entity.ActionReasonId,
                StartDate = entity.StartDate,
                RecommendedBy = entity.RecommendedBy,
                Comments = entity.Comments
            }
        };
    }

    /// <summary>
    /// Legacy <c>ShowHideActionButton</c> plus the "find record if already exists" step of each
    /// <c>btnOpen…_Execute</c>: the seven flags of the action's personal action, and the record of each kind
    /// that carries this action's id.
    /// </summary>
    public async Task<EmployeeActionDataDto> GetEmployeeActionData(EntityDto input)
    {
        var entity = await _repository.GetAll()
            .Include(a => a.PersonalAction)
            .FirstOrDefaultAsync(a => a.Id == input.Id)
            ?? throw new EntityNotFoundException(typeof(EmployeeAction), input.Id);

        var personalAction = entity.PersonalAction;

        return new EmployeeActionDataDto
        {
            EmployeeActionId = entity.Id,
            EmployeeId = entity.EmployeeId,
            StartDate = entity.StartDate,
            ReqOrgAssignment = personalAction?.ReqOrgAssignment ?? false,
            ReqBasicPay = personalAction?.ReqBasicPay ?? false,
            ReqContract = personalAction?.ReqContract ?? false,
            ReqManager = personalAction?.ReqManager ?? false,
            ReqOnHold = personalAction?.ReqOnHold ?? false,
            ReqSeparation = personalAction?.ReqSeparation ?? false,
            ReqFnFPayment = personalAction?.ReqFnFPayment ?? false,
            OrgAssignmentId = await FirstIdAsync(_orgAssignmentRepository.GetAll().Where(r => r.EmployeeActionId == entity.Id)),
            BasicPayId = await FirstIdAsync(_basicPayRepository.GetAll().Where(r => r.EmployeeActionId == entity.Id)),
            ContractId = await FirstIdAsync(_contractRepository.GetAll().Where(r => r.EmployeeActionId == entity.Id)),
            ManagerId = await FirstIdAsync(_managerRepository.GetAll().Where(r => r.EmployeeActionId == entity.Id)),
            OnHoldId = await FirstIdAsync(_onHoldRepository.GetAll().Where(r => r.EmployeeActionId == entity.Id)),
            SeparationId = await FirstIdAsync(_separationRepository.GetAll().Where(r => r.EmployeeActionId == entity.Id)),
            FnFPaymentId = await FirstIdAsync(_fnfPaymentRepository.GetAll().Where(r => r.EmployeeActionId == entity.Id))
        };
    }

    public async Task<SaveEmployeeActionOutput> CreateOrEdit(CreateOrEditEmployeeActionDto input)
    {
        return input.Id.HasValue
            ? await UpdateAsync(input)
            : await CreateAsync(input);
    }

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeActions_Create)]
    protected virtual async Task<SaveEmployeeActionOutput> CreateAsync(CreateOrEditEmployeeActionDto input)
    {
        var entity = MapToEntity(input, new EmployeeAction());
        entity.TenantId = AbpSession.TenantId ?? 0;

        await ValidateAsync(entity);

        // Routed for approval when the catalog says so, and simply recorded when it does not -- the
        // pre-workflow behaviour. HR raises this, so submission belongs here rather than in an ESS service:
        // there is no self-service screen for a personnel action and there should not be one.
        var id = await _transactionSubmitter.CreateAndSubmitAsync(
            _repository,
            entity,
            EmployeeActionWorkflowTransactionHandler.EmployeeActionRequestType,
            "PA",
            entity.PersonalActionId);

        return new SaveEmployeeActionOutput { Id = id, IsPendingApproval = IsPendingApproval(entity) };
    }

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeActions_Edit)]
    protected virtual async Task<SaveEmployeeActionOutput> UpdateAsync(CreateOrEditEmployeeActionDto input)
    {
        var entity = await _repository.GetAsync(input.Id.Value);
        MapToEntity(input, entity);

        await ValidateAsync(entity);
        await _repository.UpdateAsync(entity);

        return new SaveEmployeeActionOutput { Id = entity.Id, IsPendingApproval = IsPendingApproval(entity) };
    }

    /// <summary>
    /// Legacy <c>OnDeleting</c>: every record entered from the action is deleted with it. Each goes through its
    /// own service, so its own rules run -- end dates are re-chained, position holders updated, a settlement
    /// undone -- and a record that may not be deleted (a settled exit, a paid end of service) stops the action
    /// being deleted too. The caller needs the delete permission of each kind of record the action has.
    ///
    /// <para>Legacy order, except that the full &amp; final payment goes before the separation: an exit cannot be
    /// deleted while it is settled, so legacy's order could never delete an action carrying both.</para>
    /// </summary>
    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeActions_Delete)]
    public async Task Delete(EntityDto input)
    {
        var actionId = input.Id;

        foreach (var id in await IdsAsync(_orgAssignmentRepository.GetAll().Where(r => r.EmployeeActionId == actionId)))
        {
            await _orgAssignmentsAppService.Delete(new EntityDto(id));
        }

        foreach (var id in await IdsAsync(_basicPayRepository.GetAll().Where(r => r.EmployeeActionId == actionId)))
        {
            await _basicPaysAppService.Delete(new EntityDto(id));
        }

        foreach (var id in await IdsAsync(_contractRepository.GetAll().Where(r => r.EmployeeActionId == actionId)))
        {
            await _contractsAppService.Delete(new EntityDto(id));
        }

        foreach (var id in await IdsAsync(_managerRepository.GetAll().Where(r => r.EmployeeActionId == actionId)))
        {
            await _managersAppService.Delete(new EntityDto(id));
        }

        foreach (var id in await IdsAsync(_onHoldRepository.GetAll().Where(r => r.EmployeeActionId == actionId)))
        {
            await _onHoldsAppService.Delete(new EntityDto(id));
        }

        foreach (var id in await IdsAsync(_fnfPaymentRepository.GetAll().Where(r => r.EmployeeActionId == actionId)))
        {
            await _fnfPaymentsAppService.Delete(new EntityDto(id));
        }

        foreach (var id in await IdsAsync(_separationRepository.GetAll().Where(r => r.EmployeeActionId == actionId)))
        {
            await _separationsAppService.Delete(new EntityDto(id));
        }

        // The sub-record deletes must reach the database first: their rows point at this action.
        await CurrentUnitOfWork.SaveChangesAsync();
        await _repository.DeleteAsync(actionId);
    }

    private static Task<int?> FirstIdAsync<TEntity>(IQueryable<TEntity> query)
        where TEntity : class, IEntity<int>
    {
        return query.OrderBy(r => r.Id).Select(r => (int?)r.Id).FirstOrDefaultAsync();
    }

    private static Task<System.Collections.Generic.List<int>> IdsAsync<TEntity>(IQueryable<TEntity> query)
        where TEntity : class, IEntity<int>
    {
        return query.OrderBy(r => r.Id).Select(r => r.Id).ToListAsync();
    }

    /// <summary>Sent for approval and not yet agreed: the same rows the ApprovedOnly filter hides.</summary>
    private static bool IsPendingApproval(EmployeeAction entity)
    {
        return entity.WorkflowStatus.HasValue
               && entity.WorkflowStatus != RequestStatus.Approved
               && entity.WorkflowStatus != RequestStatus.Closed;
    }

    private async Task ValidateAsync(EmployeeAction entity)
    {
        var duplicate = await _repository.GetAll()
            .AnyAsync(a => a.Id != entity.Id
                           && a.EmployeeId == entity.EmployeeId
                           && a.PersonalActionId == entity.PersonalActionId
                           && a.StartDate == entity.StartDate);
        if (duplicate)
        {
            throw new UserFriendlyException(L("StartDateAlreadyExists", entity.StartDate.ToString("dd/MM/yyyy")));
        }
    }

    private static EmployeeAction MapToEntity(CreateOrEditEmployeeActionDto input, EmployeeAction entity)
    {
        entity.EmployeeId = input.EmployeeId;
        entity.PersonalActionId = input.PersonalActionId;
        entity.ActionReasonId = input.ActionReasonId;
        entity.StartDate = input.StartDate.Date;
        entity.RecommendedBy = input.RecommendedBy;
        entity.Comments = input.Comments;
        return entity;
    }

    private static EmployeeActionDto ToDto(EmployeeAction entity)
    {
        return new EmployeeActionDto
        {
            Id = entity.Id,
            EmployeeId = entity.EmployeeId,
            EmployeeCode = entity.Employee?.Code,
            EmployeeFullNameEn = entity.Employee?.FullNameEn,
            PersonalActionId = entity.PersonalActionId,
            PersonalActionName = entity.PersonalAction?.NameEn,
            ActionReasonId = entity.ActionReasonId,
            ActionReasonName = entity.ActionReason?.NameEn,
            StartDate = entity.StartDate,
            RecommendedBy = entity.RecommendedBy,
            Comments = entity.Comments
        };
    }
}
