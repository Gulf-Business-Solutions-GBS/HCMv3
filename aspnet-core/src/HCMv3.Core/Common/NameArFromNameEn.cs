using System;
using System.Collections.Concurrent;
using System.Reflection;

namespace HCMv3.Common;

/// <summary>
/// Legacy NameEn setter, in one place: a record whose Arabic name is empty takes its English name.
///
/// <para>
/// Legacy carried <c>NameAr = NameAr == "" || NameAr == null ? NameEn : NameAr;</c> in the <c>NameEn</c> setter of
/// nearly every master-data class. The rule only ever fills an EMPTY Arabic name -- it never overwrites one.
/// </para>
///
/// <para>
/// The screens apply the same rule as the user types (the Angular <c>nameArFromNameEn</c> directive). This is
/// the safety net for records that never pass through a screen: bulk import, the go-live loaders, and any
/// service that builds an entity itself. It is called from the DbContext for every entity being inserted or
/// updated, so it is matched by shape rather than by an interface: any entity with writable string properties
/// named exactly <c>NameEn</c> and <c>NameAr</c> is covered, including ones added later. Entities without that
/// pair cost one cached dictionary lookup.
/// </para>
///
/// <para>
/// Name parts such as <c>FirstNameEn</c>/<c>FirstNameAr</c> are deliberately not covered: legacy required both
/// to be typed on an employee and copied nothing.
/// </para>
/// </summary>
public static class NameArFromNameEn
{
    private sealed record NamePair(PropertyInfo NameEn, PropertyInfo NameAr);

    private static readonly ConcurrentDictionary<Type, NamePair> Pairs = new();

    /// <summary>
    /// Fills an empty <c>NameAr</c> from <c>NameEn</c> on <paramref name="entity"/>. Returns true when it did.
    /// </summary>
    public static bool Apply(object entity)
    {
        if (entity == null)
        {
            return false;
        }

        var pair = Pairs.GetOrAdd(entity.GetType(), FindPair);
        if (pair == null)
        {
            return false;
        }

        var nameEn = (string)pair.NameEn.GetValue(entity);
        if (string.IsNullOrWhiteSpace(nameEn))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace((string)pair.NameAr.GetValue(entity)))
        {
            return false;
        }

        pair.NameAr.SetValue(entity, nameEn);
        return true;
    }

    private static NamePair FindPair(Type type)
    {
        var nameEn = FindWritableString(type, "NameEn");
        var nameAr = FindWritableString(type, "NameAr");
        return nameEn == null || nameAr == null ? null : new NamePair(nameEn, nameAr);
    }

    private static PropertyInfo FindWritableString(Type type, string name)
    {
        var property = type.GetProperty(name, BindingFlags.Instance | BindingFlags.Public);
        return property != null
               && property.PropertyType == typeof(string)
               && property.CanRead
               && property.CanWrite
               && property.GetIndexParameters().Length == 0
            ? property
            : null;
    }
}
