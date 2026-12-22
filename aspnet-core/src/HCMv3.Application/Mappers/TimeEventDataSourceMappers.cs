using Abp.Mapperly;
using HCMv3.TimeManagement;
using HCMv3.TimeManagement.Dto;
using Riok.Mapperly.Abstractions;

namespace HCMv3.Mappers;

[Mapper]
public partial class TimeEventDataSourceToTimeEventDataSourceDtoMapper : MapperBase<TimeEventDataSource, TimeEventDataSourceDto>
{
    // Filled by the app service from the linked Time Attendance API.
    [MapperIgnoreTarget(nameof(TimeEventDataSourceDto.TimeAttAPITokenUrl))]
    public override partial TimeEventDataSourceDto Map(TimeEventDataSource source);

    [MapperIgnoreTarget(nameof(TimeEventDataSourceDto.TimeAttAPITokenUrl))]
    public override partial void Map(TimeEventDataSource source, TimeEventDataSourceDto destination);
}

[Mapper]
public partial class TimeEventDataSourceToCreateOrEditTimeEventDataSourceDtoMapper : MapperBase<TimeEventDataSource, CreateOrEditTimeEventDataSourceDto>
{
    public override partial CreateOrEditTimeEventDataSourceDto Map(TimeEventDataSource source);
    public override partial void Map(TimeEventDataSource source, CreateOrEditTimeEventDataSourceDto destination);
}

[Mapper]
public partial class TimeEventDataSourceToTimeEventDataSourceLookupDtoMapper : MapperBase<TimeEventDataSource, TimeEventDataSourceLookupDto>
{
    public override partial TimeEventDataSourceLookupDto Map(TimeEventDataSource source);
    public override partial void Map(TimeEventDataSource source, TimeEventDataSourceLookupDto destination);
}

/// <summary>
/// Maps the create/edit input onto a <see cref="TimeEventDataSource"/> entity.
/// Identity, tenant and audit columns are owned by the framework / app service, so they are ignored here.
/// </summary>
[Mapper]
public partial class CreateOrEditTimeEventDataSourceDtoToTimeEventDataSourceMapper : MapperBase<CreateOrEditTimeEventDataSourceDto, TimeEventDataSource>
{
    [MapperIgnoreTarget(nameof(TimeEventDataSource.Id))]
    [MapperIgnoreTarget(nameof(TimeEventDataSource.TenantId))]
    [MapperIgnoreTarget(nameof(TimeEventDataSource.TimeAttAPI))]
    [MapperIgnoreTarget(nameof(TimeEventDataSource.Locked))]
    [MapperIgnoreTarget(nameof(TimeEventDataSource.CreatorUserId))]
    [MapperIgnoreTarget(nameof(TimeEventDataSource.CreationTime))]
    [MapperIgnoreTarget(nameof(TimeEventDataSource.LastModifierUserId))]
    [MapperIgnoreTarget(nameof(TimeEventDataSource.LastModificationTime))]
    [MapperIgnoreTarget(nameof(TimeEventDataSource.IsDeleted))]
    [MapperIgnoreTarget(nameof(TimeEventDataSource.DeleterUserId))]
    [MapperIgnoreTarget(nameof(TimeEventDataSource.DeletionTime))]
    public override partial TimeEventDataSource Map(CreateOrEditTimeEventDataSourceDto source);

    [MapperIgnoreTarget(nameof(TimeEventDataSource.Id))]
    [MapperIgnoreTarget(nameof(TimeEventDataSource.TenantId))]
    [MapperIgnoreTarget(nameof(TimeEventDataSource.TimeAttAPI))]
    [MapperIgnoreTarget(nameof(TimeEventDataSource.Locked))]
    [MapperIgnoreTarget(nameof(TimeEventDataSource.CreatorUserId))]
    [MapperIgnoreTarget(nameof(TimeEventDataSource.CreationTime))]
    [MapperIgnoreTarget(nameof(TimeEventDataSource.LastModifierUserId))]
    [MapperIgnoreTarget(nameof(TimeEventDataSource.LastModificationTime))]
    [MapperIgnoreTarget(nameof(TimeEventDataSource.IsDeleted))]
    [MapperIgnoreTarget(nameof(TimeEventDataSource.DeleterUserId))]
    [MapperIgnoreTarget(nameof(TimeEventDataSource.DeletionTime))]
    public override partial void Map(CreateOrEditTimeEventDataSourceDto source, TimeEventDataSource destination);
}
