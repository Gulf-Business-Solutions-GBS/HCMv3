using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HCMv3.Migrations
{
    /// <summary>
    /// Data-only migration: every "empty" date that a browser round trip shifted off midnight on 01/01/0001
    /// (typically 01/01/0001 23:48, see <c>HCMv3ClockProvider</c>) is reset to exactly 01/01/0001 00:00:00, in
    /// every datetime2 column of every table. The engines compared against the exact minimum, so a shifted empty
    /// date counted as a real one: a shifted DoNoAccountAfter made the payroll engine skip every period of an
    /// employee while reporting success.
    ///
    /// <para>No schema change, so no Designer file. Idempotent: a second run finds nothing to update. Dynamic SQL
    /// on purpose: it names no column, so the idempotent deploy script is not affected by columns added or
    /// dropped by other migrations.</para>
    /// </summary>
    [DbContext(typeof(EntityFrameworkCore.HCMv3DbContext))]
    [Migration("20261205120000_Reset_Shifted_Empty_Dates")]
    public partial class Reset_Shifted_Empty_Dates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
DECLARE @sql nvarchar(max) = N'';

SELECT @sql = @sql
    + N'UPDATE ' + QUOTENAME(c.TABLE_SCHEMA) + N'.' + QUOTENAME(c.TABLE_NAME)
    + N' SET ' + QUOTENAME(c.COLUMN_NAME) + N' = ''0001-01-01'''
    + N' WHERE ' + QUOTENAME(c.COLUMN_NAME) + N' > ''0001-01-01'' AND ' + QUOTENAME(c.COLUMN_NAME) + N' < ''0001-01-02'';'
    + CHAR(10)
FROM INFORMATION_SCHEMA.COLUMNS c
JOIN INFORMATION_SCHEMA.TABLES t ON t.TABLE_SCHEMA = c.TABLE_SCHEMA AND t.TABLE_NAME = c.TABLE_NAME
WHERE t.TABLE_TYPE = 'BASE TABLE'
  AND c.DATA_TYPE = 'datetime2'
  AND c.TABLE_NAME <> '__EFMigrationsHistory';

EXEC sp_executesql @sql;
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Data correction only; the shifted values are not worth restoring.
        }
    }
}
