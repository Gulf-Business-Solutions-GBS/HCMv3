using System;
using System.Linq;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Domain.Entities;
using Abp.Domain.Repositories;
using Abp.Domain.Uow;
using Abp.UI;
using HCMv3.PersonnelAdministration;
using HCMv3.TravelManagement;
using HCMv3.TravelManagement.Dto;
using HCMv3.Workflow;
using HCMv3.Workflow.Services;
using NSubstitute;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.TravelManagement;

/// <summary>
/// The Travel Cancellation Request, ported from legacy
/// <c>HCM10.Module/BusinessObjects/Workflow/Travel/TravelDeskCancellationRequest.cs</c>: its three
/// validations (legacy <c>WorkFlowServices.cs</c> lines 4462-4547) and its effect on approval (legacy
/// <c>TravelDeskRequest.OnSaving</c> lines 255-292: cost lines, legs and the trip are deleted).
/// </summary>
// ReSharper disable once InconsistentNaming
public class TravelCancellation_Tests : TravelManagementAppServiceTestBase
{
    /// <summary>Plays a routed type: the request is inserted and left waiting for approval.</summary>
    private class RoutingSubmitter : IAdminTransactionSubmitter
    {
        public async Task<int> CreateAndSubmitAsync<TEntity>(IRepository<TEntity> repository, TEntity entity,
            string requestType, string requestNumberPrefix, int? subTypeId = null, bool recordDirectly = false)
            where TEntity : class, IEntity<int>, IHasEmployeeId, IWorkflowEnabledEntity
        {
            entity.WorkflowStatus = RequestStatus.Open;
            await repository.InsertAsync(entity);
            return entity.Id;
        }

        public async Task<int> CreateAndSubmitForSubjectAsync<TEntity>(IRepository<TEntity> repository, TEntity entity,
            string requestType, string requestNumberPrefix, int subjectEmployeeId, int? subTypeId = null,
            bool recordDirectly = false)
            where TEntity : class, IEntity<int>, IWorkflowEnabledEntity
        {
            entity.WorkflowStatus = RequestStatus.Open;
            await repository.InsertAsync(entity);
            return entity.Id;
        }
    }

    private TravelCancellationService CreateDomainService() =>
        new TravelCancellationService(
            FakeRepository.For<TravelCancellationRequest>(Context),
            FakeRepository.For<Travel>(Context),
            FakeRepository.For<TravelDetail>(Context),
            FakeRepository.For<TravelDetailCost>(Context))
        {
            UnitOfWorkManager = Substitute.For<IUnitOfWorkManager>(),
            LocalizationManager = LocalIocManager.Resolve<Abp.Localization.ILocalizationManager>()
        };

    private TravelCancellationRequestsAppService CreateAppService(IAdminTransactionSubmitter submitter = null) =>
        CreateService(() => new TravelCancellationRequestsAppService(
            FakeRepository.For<TravelCancellationRequest>(Context),
            FakeRepository.For<Travel>(Context),
            FakeRepository.For<TravelCancelReason>(Context),
            CreateDomainService(),
            submitter ?? new HCMv3.Tests.PerformanceManagement.FakeAdminTransactionSubmitter()));

    /// <summary>An approved trip with one leg and one cost line.</summary>
    private int CreateTripWithLegAndCost(RequestStatus? status = null)
    {
        var travelId = CreateTravel(CreateEmployee(), CreateTravelType());
        var travel = Context.Travels.Single(t => t.Id == travelId);
        travel.WorkflowStatus = status;

        var expenseType = new ExpenseType { TenantId = 1, NameEn = "Air Fare", NameAr = "Air Fare" };
        Context.ExpenseTypes.Add(expenseType);
        Context.SaveChanges();

        var leg = new TravelDetail
        {
            TenantId = 1,
            TravelId = travelId,
            DepartureId = CreateTravelDestination("Kuwait"),
            ArrivalId = CreateTravelDestination("Dubai"),
            DepartureDate = new DateTime(2024, 1, 1),
            ArrivalDate = new DateTime(2024, 1, 3)
        };
        Context.TravelDetails.Add(leg);
        Context.SaveChanges();

        Context.TravelDetailCosts.Add(new TravelDetailCost
        {
            TenantId = 1,
            TravelDetailId = leg.Id,
            ExpenseTypeId = expenseType.Id,
            Amount = 100
        });
        Context.SaveChanges();

        return travelId;
    }

    // ------------------------------------------------------------------ the rules

    [Fact]
    public async Task Should_Refuse_A_Request_With_No_Travel()
    {
        await Should.ThrowAsync<UserFriendlyException>(() =>
            CreateDomainService().ValidateAsync(new TravelCancellationRequest { TravelId = 0 }));
    }

    [Theory]
    [InlineData(RequestStatus.Open)]
    [InlineData(RequestStatus.Draft)]
    [InlineData(RequestStatus.Rejected)]
    public async Task Should_Refuse_To_Cancel_A_Travel_That_Is_Not_Approved(RequestStatus status)
    {
        var travelId = CreateTripWithLegAndCost(status);

        await Should.ThrowAsync<UserFriendlyException>(() =>
            CreateDomainService().ValidateAsync(new TravelCancellationRequest { TravelId = travelId }));
    }

    [Fact]
    public async Task Should_Refuse_A_Second_Cancellation_Request_For_The_Same_Travel()
    {
        var travelId = CreateTripWithLegAndCost();
        Context.TravelCancellationRequests.Add(new TravelCancellationRequest
        {
            TenantId = 1, TravelId = travelId, WorkflowStatus = RequestStatus.Open
        });
        Context.SaveChanges();

        await Should.ThrowAsync<UserFriendlyException>(() =>
            CreateDomainService().ValidateAsync(new TravelCancellationRequest { TravelId = travelId }));
    }

    [Fact]
    public async Task Should_Allow_A_New_Request_After_A_Rejected_One()
    {
        var travelId = CreateTripWithLegAndCost();
        Context.TravelCancellationRequests.Add(new TravelCancellationRequest
        {
            TenantId = 1, TravelId = travelId, WorkflowStatus = RequestStatus.Rejected
        });
        Context.SaveChanges();

        await Should.NotThrowAsync(() =>
            CreateDomainService().ValidateAsync(new TravelCancellationRequest { TravelId = travelId }));
    }

    // ------------------------------------------------------------------ the effect

    [Fact]
    public async Task Should_Delete_Cost_Lines_Legs_And_The_Travel_When_Cancelled()
    {
        var travelId = CreateTripWithLegAndCost();

        await CreateDomainService().CancelTravelAsync(travelId);

        Context.TravelDetailCosts.Count().ShouldBe(0);
        Context.TravelDetails.Count().ShouldBe(0);
        Context.Travels.Count().ShouldBe(0);
    }

    [Fact]
    public async Task Should_Do_Nothing_When_The_Travel_Is_Already_Gone()
    {
        var travelId = CreateTripWithLegAndCost();
        var service = CreateDomainService();
        await service.CancelTravelAsync(travelId);

        await Should.NotThrowAsync(() => service.CancelTravelAsync(travelId));
    }

    // ------------------------------------------------------------------ the screen

    [Fact]
    public async Task Should_Cancel_The_Travel_At_Once_When_The_Request_Is_Not_Routed()
    {
        var travelId = CreateTripWithLegAndCost();
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditTravelCancellationRequestDto
        {
            TravelId = travelId,
            RequestComments = "Meeting called off"
        });

        var request = Context.TravelCancellationRequests.Single();
        request.RequestComments.ShouldBe("Meeting called off");
        request.EmployeeId.ShouldNotBeNull();
        Context.Travels.Count().ShouldBe(0);
        Context.TravelDetails.Count().ShouldBe(0);
    }

    [Fact]
    public async Task Should_Keep_The_Travel_While_A_Routed_Request_Waits_For_Approval()
    {
        var travelId = CreateTripWithLegAndCost();
        var service = CreateAppService(new RoutingSubmitter());

        await service.CreateOrEdit(new CreateOrEditTravelCancellationRequestDto { TravelId = travelId });

        Context.TravelCancellationRequests.Single().WorkflowStatus.ShouldBe(RequestStatus.Open);
        Context.Travels.Count().ShouldBe(1);
        Context.TravelDetails.Count().ShouldBe(1);
    }

    [Fact]
    public async Task Should_List_A_Request_With_The_Fields_Of_Its_Travel()
    {
        var travelId = CreateTripWithLegAndCost();
        var service = CreateAppService(new RoutingSubmitter());
        await service.CreateOrEdit(new CreateOrEditTravelCancellationRequestDto { TravelId = travelId });

        var result = await service.GetAll(new GetAllTravelCancellationRequestsInput());

        result.TotalCount.ShouldBe(1);
        var row = result.Items[0];
        row.TravelCode.ShouldBe(Context.Travels.Single().Code);
        row.TravelTypeNameEn.ShouldBe("Business");
        row.StartDate.ShouldBe(new DateTime(2024, 1, 1));
        row.EndDate.ShouldBe(new DateTime(2024, 1, 5));
        row.WorkflowStatus.ShouldBe(RequestStatus.Open);
    }

    [Fact]
    public async Task Should_Offer_Only_Approved_Travels_Without_A_Cancellation_Request()
    {
        var approved = CreateTripWithLegAndCost();
        var pending = CreateTravel(CreateEmployee(), CreateTravelType());
        Context.Travels.Single(t => t.Id == pending).WorkflowStatus = RequestStatus.Open;
        var alreadyRequested = CreateTravel(CreateEmployee(), CreateTravelType());
        Context.TravelCancellationRequests.Add(new TravelCancellationRequest
        {
            TenantId = 1, TravelId = alreadyRequested, WorkflowStatus = RequestStatus.Open
        });
        Context.SaveChanges();

        var result = await CreateAppService().GetTravelsForLookup();

        result.Items.Select(t => t.Id).ShouldBe(new[] { approved });
    }

    [Fact]
    public async Task Should_Refuse_To_Change_The_Travel_Of_A_Request()
    {
        var travelId = CreateTripWithLegAndCost();
        var otherTravelId = CreateTravel(CreateEmployee(), CreateTravelType());
        var service = CreateAppService(new RoutingSubmitter());
        await service.CreateOrEdit(new CreateOrEditTravelCancellationRequestDto { TravelId = travelId });
        var id = Context.TravelCancellationRequests.Single().Id;

        await Should.ThrowAsync<UserFriendlyException>(() =>
            service.CreateOrEdit(new CreateOrEditTravelCancellationRequestDto { Id = id, TravelId = otherTravelId }));
    }

    [Fact]
    public async Task Should_Update_The_Comments_Of_A_Request()
    {
        var travelId = CreateTripWithLegAndCost();
        var service = CreateAppService(new RoutingSubmitter());
        await service.CreateOrEdit(new CreateOrEditTravelCancellationRequestDto { TravelId = travelId });
        var id = Context.TravelCancellationRequests.Single().Id;

        await service.CreateOrEdit(new CreateOrEditTravelCancellationRequestDto
        {
            Id = id, TravelId = travelId, RequestComments = "Changed"
        });

        var forEdit = await service.GetTravelCancellationRequestForEdit(new EntityDto(id));
        forEdit.TravelCancellationRequest.RequestComments.ShouldBe("Changed");
        forEdit.Travel.Id.ShouldBe(travelId);
    }

    [Fact]
    public async Task Should_Delete_A_Request_That_Is_Still_Waiting()
    {
        var travelId = CreateTripWithLegAndCost();
        var service = CreateAppService(new RoutingSubmitter());
        await service.CreateOrEdit(new CreateOrEditTravelCancellationRequestDto { TravelId = travelId });

        await service.Delete(new EntityDto(Context.TravelCancellationRequests.Single().Id));

        Context.TravelCancellationRequests.Count().ShouldBe(0);
        Context.Travels.Count().ShouldBe(1);
    }

    [Fact]
    public async Task Should_Refuse_To_Delete_A_Request_That_Has_Taken_Effect()
    {
        var travelId = CreateTripWithLegAndCost();
        var service = CreateAppService();
        await service.CreateOrEdit(new CreateOrEditTravelCancellationRequestDto { TravelId = travelId });

        await Should.ThrowAsync<UserFriendlyException>(() =>
            service.Delete(new EntityDto(Context.TravelCancellationRequests.Single().Id)));
    }
}
