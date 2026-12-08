using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Abp.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.PayrollManagement;

/// <summary>
/// Resolves wage type names for Grade child grids whose rows carry only a <c>WageTypeId</c> (no navigation
/// property), so the lists show names instead of raw ids.
/// </summary>
internal static class WageTypeNameLookup
{
    public static async Task<Dictionary<int, string>> GetNamesAsync(
        IRepository<WageType> wageTypeRepository, IEnumerable<int?> wageTypeIds)
    {
        var ids = wageTypeIds.Where(id => id.HasValue).Select(id => id.Value).Distinct().ToList();
        if (ids.Count == 0)
        {
            return new Dictionary<int, string>();
        }

        return await wageTypeRepository.GetAll()
            .Where(w => ids.Contains(w.Id))
            .ToDictionaryAsync(w => w.Id, w => w.NameEn);
    }

    public static string NameOf(Dictionary<int, string> names, int? wageTypeId)
    {
        return wageTypeId.HasValue && names.TryGetValue(wageTypeId.Value, out var name) ? name : null;
    }
}
