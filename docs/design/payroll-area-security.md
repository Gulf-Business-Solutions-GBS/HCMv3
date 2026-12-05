# Payroll area security for the Run path

Status: design for review, 2026-11-01. No code has been written. Read from branch `HK_Master`.

## 1. The problem

Anyone with `Pages_PayrollManagement_PayrollEngine_Run` can run any payroll area in their tenant. A company with one payroll team per area cannot separate them today.

This is new behaviour, not a port. The legacy screen fills its area list with every `PayrollArea` (`uscPayrollEngine.BindPayrollArea`, line 130). I did not check whether legacy XAF role permissions narrowed that list at runtime. The payroll legacy-parity rule covers calculations, and this design changes none.

## 2. What it does

1. A payroll area can be marked **Secured**, with a list of roles allowed to work with it.
2. An area that is not secured behaves exactly as it does today.
3. A secured area can be run only by users holding one of its roles, and they still need the Run permission.
4. The Payroll Engine screen lists only the areas the user may use.

Nothing changes for any tenant until someone secures an area, so it works as delivered with no setup step.

## 3. Options considered

| Option | Verdict | Why |
|---|---|---|
| **A. `IsSecured` + role list on the area** | **Recommended** | Same shape as `WageType.IsSecured` + `WageTypeSecurityRole`, which is already in the product. Users inherit it through ordinary Zero roles |
| B. One Zero permission per area | Rejected | Zero permissions are fixed definitions in code, shared by all tenants. Areas are tenant data |
| C. Reuse row-level security (`SysUserOrgUnitData`, `IRlsService`) | Rejected | It answers "which employees", through org units. The area is read from `EmployeeOrgAssignment.PayrollAreaId` first, so org units do not reliably decide the area. It also depends on the tenant-wide `EnableRowLevelSecurity` switch |
| D. Zero organization units | Rejected | Same mismatch as C |

Option A reuses Zero's roles and users, and adds only the link from area to role.

## 4. Data model (Core layer)

**`PayrollArea`** gets one new column:

```csharp
public virtual bool IsSecured { get; set; }   // default false
```

**New entity `PayrollAreaSecurityRole`**, a copy of the `WageTypeSecurityRole` pattern:

```csharp
public class PayrollAreaSecurityRole : FullAuditedEntity, IMustHaveTenant
{
    public int TenantId { get; set; }
    public virtual int PayrollAreaId { get; set; }
    public virtual PayrollArea PayrollArea { get; set; }
    public virtual int RoleId { get; set; }
    public virtual Role Role { get; set; }
}
```

An explicit flag is safer than "no rows means open". Removing the last role from a secured area then locks it, rather than quietly opening it to everyone.

## 5. The check (Core layer, new file)

`IPayrollAreaAccessChecker`, a domain service:

| Method | Use |
|---|---|
| `GetAccessibleAreaIdsAsync()` | Fills the dropdown and filters lists |
| `CanAccessAsync(string areaName)` | True or false |
| `EnsureAccessAsync(string areaName)` | Throws `AbpAuthorizationException` with a localized message |
| `EnsureEmployeesAccessibleAsync(string codes, DateTime asOn)` | Checks the area of each named employee |

**Rules:**
- The user's roles come from `UserManager.GetRolesAsync`, so roles received through Zero organization units count too.
- Areas are matched by name, because the engine and its screens pass names. If two areas share a name, the user needs access to all of them.
- A name that matches no area passes, so the engine's own "not found" message still appears.
- The tenant filter applies automatically, because both tables are `IMustHaveTenant`.

**The employee code check is essential.** With autorun off, named employees skip the area filter. Without this check, a user could select an open area and type the code of an employee in a secured one. The check resolves each employee's area through `IEmployeePayrollAreaResolver`.

## 6. Where it is enforced

The check runs when the request arrives, in the application layer, matching how the Run permission works. **The engine and job do not check it**, because they run as a system process and have no user request to refuse.

| Entry point | Change |
|---|---|
| `PayrollEngineAppService.RunPayrollEngine` | Check the area, then the employee codes, before queueing |
| `PayrollEngineAppService` Stop, status, employee grid | Add the area name and use the existing `EngineRunScope` by `RunKey`, as the Time Engine does. See below |
| `PayrollEngineAppService.ClearPayrollEngineProgress`, `AbandonStalePayrollEngineRuns` | Refuse for a user who cannot access every area, because they act on all of the tenant's runs |
| `PayrollRunSetupAppService` context, dates, candidates, codes, Excel | Check the area |
| `PayrollRunSetupAppService`, new `GetPayrollAreasForRun` | Dropdown source, filtered, gated on the Payroll Engine permission |
| `PayrollRetroReviewAppService.EnsurePayrollAreaAsync` | Add the check inside this existing guard, which covers its area-based methods |
| `GoLiveSetupAppService.PrepareRunAsync` | Check the area, because it calls the engine directly |
| `PayrollEngineAutorunBackgroundWorker` | **Exempt.** It is a tenant-configured system run with no user |

**Two existing problems this fixes:**
- **Stop can hit the wrong area.** `StopPayrollEngine` passes no area, so it flags the newest running run of any area. With two areas running, one user can stop the other's run. This matters even if security is never switched on.
- **The dropdown permission trap.** The screen calls `PayrollAreasAppService.GetAll`, which needs the Payroll Areas permission. The new method removes that dependency.

**One known leak:** the screen's run history lists `ExecutionLog` rows, whose text names the area and employee codes. The log has no area column. Phase 1 should filter by the text in `Parameters`, or hide that grid from users who lack access to every area. I recommend hiding it, because text matching is fragile.

## 7. Managing it (UI)

- **New permission** `Pages_PayrollManagement_PayrollAreas_Security`. Without it, a clerk with area Edit rights could add their own role to an area.
- **Payroll Areas screen:** a new Security row action opens a modal with the Secured tick and a role multi-select.
- **Save rule:** Secured cannot be saved with no roles.
- **New files:** `PayrollAreaSecurityAppService`, its DTOs and the Angular modal. The existing wage type screen is the pattern.
- **Template files touched:** one constant in `AppPermissions`, one line in `AppAuthorizationProvider`, one `DbSet` in `HCMv3DbContext`.
- **Also needed:** localization keys in the XML files, the F1 help page in English and Arabic, and regenerated proxies.

Changes are audited through `FullAuditedEntity`.

## 8. What this does not protect

Securing the Run path does not hide an area's data. A user barred from running an area can still do the following, if they hold the relevant permissions:

- See its salaries on salary register screens and in many of the payroll reports.
- Lock, close or unlock its period with `PayrollControlRecordsAppService.SetState`.
- Delete or unlock registers with `PayrollAdminToolsAppService`.
- Run its Time Engine or Cost Engine, and generate its bank files.

A second phase could extend the same checker to these. `IPayrollAreaAccessChecker` is designed so they can call it later. The reports are a large list and deserve their own review.

## 9. Tests (`aspnet-core/test/HCMv3.Tests/`)

**`PayrollAreaAccessChecker_Tests`**
- An unsecured area is open to any user.
- A secured area allows a holder of a listed role and refuses others.
- A secured area with no roles refuses everyone.
- A role received through an organization unit counts.
- Duplicate names need access to all matching areas.
- An unknown name passes.
- One tenant's rows do not affect another tenant.

**`PayrollEngineAppService` tests**
- A refused run queues no job.
- An open area with a secured employee's code is refused.
- Stop affects only the named area.
- The status call returns only the named area's run.

**Other tests**
- The dropdown returns only accessible areas.
- `RetroReview` and Go-Live refuse a barred user.
- The autorun worker still queues secured areas.
- Securing with no roles is refused on save.

## 10. Risks

| Risk | Handling |
|---|---|
| Admin locks everyone out of an area | Save rule above. Anyone with the Security permission can fix it, because that screen does not depend on area access |
| Off-cycle runs move the pay-in date, so an employee's area could differ on that date | Check with the same date the engine ends up using, and cover it with a test |
| Role changes after queueing | Accepted. A queued run finishes, the same as with permissions |
| Screen's shared `engine-run-progress` component is used by other engines | The area name is an optional addition, and other engines are unchanged |

## 11. Decisions needed

1. **Roles or individual users?** I recommend roles. It matches the wage type pattern and your earlier role-only decision for field-level security. A single person can still have a dedicated role.
2. **Should the tenant Admin role bypass the check?** I recommend no bypass. Admin can be added to the list, and it keeps the audit trail honest.
3. **Is Go-Live covered?** I recommend yes, since it runs the same engine.
4. **Should the second phase (section 8) follow straight after?** I recommend deciding after Phase 1 is tested. Payroll teams that need separation will likely want it, because Phase 1 alone does not hide salaries.
