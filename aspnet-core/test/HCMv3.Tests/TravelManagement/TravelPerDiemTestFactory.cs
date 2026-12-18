using Abp.Domain.Uow;
using HCMv3.PersonnelAdministration;
using HCMv3.TravelManagement;
using NSubstitute;

namespace HCMv3.Tests.TravelManagement;

/// <summary>Builds a real <see cref="TravelPerDiemService"/> over the private travel test context.</summary>
internal static class TravelPerDiemTestFactory
{
    public static TravelPerDiemService Create(TravelManagementTestDbContext context)
    {
        return new TravelPerDiemService(
            FakeRepository.For<EmployeeOrgAssignment>(context),
            FakeRepository.For<TravelPerDiem>(context),
            FakeRepository.For<ExpenseType>(context))
        {
            UnitOfWorkManager = Substitute.For<IUnitOfWorkManager>()
        };
    }
}
