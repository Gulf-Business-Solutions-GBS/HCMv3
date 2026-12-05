# Payroll Engine: what happens after you click Run

A troubleshooting map of the code, read from branch `HK_Master` on 2026-11-01. It was traced by reading the code. No payroll was run to confirm it.

**Folders used below**

| Short name | Folder |
|---|---|
| `Screen/` | `angular/src/app/admin/payroll-management/payroll-engine/` |
| `App/` | `aspnet-core/src/HCMv3.Application/PayrollManagement/` |
| `Svc/` | `aspnet-core/src/HCMv3.Core/PayrollManagement/Services/` |

## 1. The whole path at a glance

```
Run button
 └ payroll-engine.component.ts: screen checks, confirm box, queueRun()
    └ PayrollEngineAppService.RunPayrollEngine        permission + input checks, queues a job
       └ PayrollEngineBackgroundJob.ExecuteAsync      sets tenant and user, never retries
          └ PayrollEngineService.RunAsync / RunCoreAsync   control record, calendar, settings
             └ CreateSalaryRegisterAsync              employee list, batches of 10
                └ ProcessEmployeeAsync                per-employee checks  (error = this employee only)
                   ├ RunTimeEngineAutorunAsync        only if autorun is on
                   └ ProcessRegularEmployeeAsync or ProcessOffCycleEmployeeAsync
                      └ for each month (retro months + pay month): one SalaryRegister
                         └ RunPayrollCalculationAsync
                            ├ TimeTypeCumulationService.RunAsync   4xxx / 5xxx day counts
                            └ for each WageType by PayrollOrder
                               └ DispatchWageTypeAsync             picks ONE calculator
                                  └ last wage type: 9000 Net Pay
```

## 2. Step by step

### A. On the screen (`Screen/payroll-engine.component.ts`)
1. The route and menu need permission `Pages.PayrollManagement.PayrollEngine`.
2. The screen warns if the period state is wrong. A regular run needs a locked period. An off-cycle run needs a closed period and employee codes.
3. It shows a confirm box with area, period, run type and employee count.
4. `queueRun()` calls `runPayrollEngine`, then polls for progress.

These screen checks are only early warnings. The engine repeats them.

### B. Queueing (`App/PayrollEngineAppService.cs`, `RunPayrollEngine`)
1. Checks permission `Pages_PayrollManagement_PayrollEngine_Run`.
2. Requires a pay date and a payroll area name.
3. For a simulation, checks the `AllowSimulationRun` setting.
4. For an off-cycle run, requires a reason.
5. Refuses if the same area already has a run active.
6. Enqueues `PayrollEngineBackgroundJob` with `TenantId` and `UserId`, then returns.

**Nothing is calculated in this request.** A success message only means the job was queued.

### C. The job (`App/PayrollEngineBackgroundJob.cs`)
1. Sets the session to the starter's tenant and user, and sets the tenant on the unit of work.
2. Asks for batched saving using `PayrollEngineBatches.Size` (ten employees, per the class comment).
3. Calls `IPayrollEngineService.RunAsync`.
4. Never rethrows, because a retry would be a second payroll. A failure goes on the run's progress row and in the log.

### D. Run-level checks (`Svc/PayrollEngineService.cs`, `RunCoreAsync`, line 252)
A failure here stops the whole run.

| Check | Message | Where |
|---|---|---|
| Control record exists for the area | Payroll Control Record not found | `RunCoreAsync` |
| Calendar row exists for that month and year | Payroll Calender does not have record | `RunCoreAsync` |
| Regular: `CalendarMonthEnd` = pay date and period locked | not locked or is not current | `PayrollControlRecordGuard.cs:66` |
| Off-cycle: codes given, period closed, date valid. Also works out the pay-in date | not Closed or is not current | `PayrollControlRecordGuard.cs:108` |
| No other run active for the area | Payroll is already running | `EnsureNoRunInProgressAsync` |

`LoadSettingsAsync` (line 726) reads all settings once into `PayrollEngineSettings`. A settings change made during a run does not apply to that run.

### E. Choosing employees (`Svc/PayrollEngineService.EmployeeSelection.cs`)
- **Autorun off, no codes:** active employees in the area, via `EmployeePayrollAreaResolver`.
- **Autorun off, codes given:** those codes only. Area and active-status filters are **not** applied.
- **Autorun on, regular:** active employees in the area, narrowed by the codes.
- **Autorun on, off-cycle:** chosen by reason (Advance Leave, End Of Service, Leave Encashment), narrowed by the codes.

`EmployeePayrollAreaResolver` (`Svc/IEmployeePayrollAreaResolver.cs`) reads `EmployeeOrgAssignment.PayrollAreaId` first. If that is empty, it falls back to the org unit's `OrgUnitProfile.PayrollAreaId`.

### F. Per-employee checks (`Svc/PayrollEngineService.Employee.cs`, line 30)
A failure here fails this employee only, and the run continues.

- Joining date, contract start and contract end. These become a silent skip when no codes were given, and an error when codes were given.
- Org assignment, the employee's own payroll area, and that area's control record.
- `EmployeePayrollStatus` exists, and `NextTimeEvaluationFrom` is not behind the off-cycle date.
- `EmployeeOnHold` flags (`BuildOnHoldFlags`, line 247). On a regular run, a full hold fails the employee.
- Not returned from leave (`ResolveNotReturnFromLeaveAbsence`, line 296).

If `EnableTimeEngineAutorun` is on, the Time Engine runs for the employee first (`PayrollEngineService.TimeEngineAutorun.cs`).

### G. Building registers (`Svc/PayrollEngineService.Register.cs`)
`CollectPayrollPeriods` (`Employee.cs:376`) lists the months to calculate:
- Every month end from `EarliestMasterDataChange`, and from `AccountedTo` + 1 month, up to the pay date. Off-cycle runs use the first of these only for End Of Service.
- Limited by `EarliestEvaluationDate` and the joining date. `DoNoAccountAfter` skips later months.

Each month gets one `SalaryRegister`:
- `ForPeriod` is the month being calculated. `InPeriod` is the month being paid. Retro months have `ForPeriod` earlier than `InPeriod`.
- An existing register is reused, and **its lines are deleted and recalculated**.
- Regular runs demote older registers for that month to `Last` or `Archive` (`ApplyPayrollResultTypeAgeingAsync`, line 312).
- After success, `AccountedTo` moves to the pay date and `EarliestMasterDataChange` resets, unless the employee has a hold or it is a non-end-of-service off-cycle.

### H. Calculating one register (`Svc/PayrollEngineService.WageTypeLoop.cs`, line 38)
1. Loads time registers and clears advance recovery rows (2005, 2011).
2. If `EnableTimeRegisterApproval` is on, any unapproved day fails the employee.
3. Builds `PayrollCalculationContext`, the object every calculator reads.
4. Runs `TimeTypeCumulationService.RunAsync`, which writes the day counts onto the register. **Most money rules read these numbers back.**
5. Loads all active non-TimeType wage types, ordered by `PayrollOrder`.
6. For each one, `AllowCalcWageTypeAsync` skips it if a `WageTypeException` wage type already has a non-zero line.
7. `DispatchWageTypeAsync` (line 357) sends it to **the first matching arm only**:

| Order | Test | Calculator (`Svc/`) | Hold rule |
|---|---|---|---|
| 1 | `WageType.IncludeInArrearPay` | `PayrollArrearCalculationService` | None here |
| 2 | Wage type on employee's basic pay | `EmployeeBasicPayCalculationService` | `BasicPay` hold blanks number and amount, keeps rate |
| 3 | Has payment, recurring payment or sub-group payment | `EmployeePaymentCalculationService` | `AllEarnings` / `AllDeductions` |
| 4 | Leave wage type, or code 1052 encashment | `EmployeeLeavePayCalculationService` | `LeavePay` |
| 5 | Wage type of an overtime row in the period | `EmployeeOvertimePayCalculationService` | `AllEarnings` |
| 6 | Has a calculator (tables below) | `WageTypeCalculatorResolver` | Four gates, below |
| 7 | Wage type of an attendance row | `EmployeeAttendancePayCalculationService` | None |

**The four resolver gates** (`WageTypeCalculatorResolver.cs`, line 108), in order:
1. Wage type exception.
2. Not returned from leave. Only provisions and 9000 continue.
3. `IsOnHold`: all earnings or all deductions held.
4. `AllowToCalculate`: stops once the pay date is past the month end of the employee's last day in service.

Many calculators then apply `PayrollRunGates`, which decides whether that wage type runs on this kind of off-cycle.

## 3. Which class calculates what

### Salary and earnings
| Item | Class in `Svc/` |
|---|---|
| Basic salary and allowances on basic pay | `EmployeeBasicPayCalculationService` |
| Billing method logic (calendar days, working days, fixed days, fixed amount) | Same class, from line 272 |
| Payments and recurring payments | `EmployeePaymentCalculationService` |
| Overtime | `EmployeeOvertimePayCalculationService` |
| Attendance pay | `EmployeeAttendancePayCalculationService` |
| Leave pay, encashment (1052) | `EmployeeLeavePayCalculationService` |
| Arrears | `PayrollArrearCalculationService` |
| Social security allowance (5) | `SocialSecurityAllowanceWageTypeCalculator` |
| Company / employee insurance pay (7 / 9) | `CompanyInsurancePayWageTypeCalculator`, `EmployeeInsurancePayWageTypeCalculator` |
| Fund pay (25) | `FundPayWageTypeCalculator` |
| Average commission / ticket / bonus (27 / 29 / 31) | `AverageCommissionWageTypeCalculator`, `AverageTicketWageTypeCalculator`, `AverageBonusWageTypeCalculator` |
| Health reimbursement (33) | `HealthReimbursePayWageTypeCalculator` |
| Service bonus (35) | `ServiceBonusWageTypeCalculator` |
| Loan pay (1006) | `LoanPayWageTypeCalculator` |
| Indemnity pay (1010) | `IndemnityPayWageTypeCalculator`, `IndemnityCalculationService` |
| Travel per diem (found through `TravelType`) | `TravelPerDiemPayWageTypeCalculator` |

### Deductions
| Item | Class in `Svc/` |
|---|---|
| Employee / employer PIFSS social security (1 / 3) | `EmployeePifssDeductionWageTypeCalculator`, `EmployerPifssDeductionWageTypeCalculator`, base `SocialSecurityDeductionCalculatorBase` |
| Company / employee insurance recovery (11 / 13) | `CompanyInsuranceDeductionWageTypeCalculator`, `EmployeeInsuranceDeductionWageTypeCalculator`, base `InsuranceRecoveryDeductionCalculatorBase` |
| Fund deduction (23) | `FundDeductionWageTypeCalculator` |
| Late / early (2000), after monthly tolerance (2010) | `LateEarlyDeductionWageTypeCalculator`, `LateEarlyDeductionAfterMonthlyToleranceWageTypeCalculator`, base `LateEarlyDeductionCalculatorBase` |
| Absent unpaid days (2007) | `AbsentUnpaidDaysDeductionWageTypeCalculator` |
| Loan recovery (found through `LoanType`, usually 2001) | `LoanRecoveryDeductionWageTypeCalculator` |
| Advance recovery (2005) | `PayrollAdvancePaymentService` |
| Last month recovery (2011) | Written by `NetPayWageTypeCalculator`, cleared by `PayrollAdvancePaymentService` |

### Provisions
| Item | Class in `Svc/` |
|---|---|
| Indemnity (3000), total (3003) | `IndemnityProvisionWageTypeCalculator`, `TotalIndemnityProvisionWageTypeCalculator`, `IndemnityCalculationService` |
| Annual leave (3001), total (3004) | `AnnualLeaveProvisionWageTypeCalculator`, `TotalAnnualLeaveProvisionWageTypeCalculator`, `AnnualLeaveProvisionService` |
| Ticket (3002), total (3005) | `TicketProvisionWageTypeCalculator`, `TotalTicketProvisionWageTypeCalculator` |

Run-type rules are in `ProvisionCalculationGates`, and they differ by code. 3000, 3001, 3003 and 3004 allow advance leave. 3002, 3005 and 1010 allow end of service.

### Day counts (4xxx, with 5xxx arrear twins)
`TimeTypeCumulationService` writes them. `ITimeTypeCumulationService.cs` has a table of every code and its source. It uses `PayrollDayCountService`, `AccrualService` and `IndemnityCalculationService`.

| Code | Meaning | Code | Meaning |
|---|---|---|---|
| 4000 | Annual leave paid days | 4011 | Active days |
| 4001 | Absent unpaid days | 4014 | Present days |
| 4002 / 4003 | Sick paid / unpaid | 4015 | Paid days |
| 4004 | Indemnity days | 4020 | Inactive days |
| 4007 / 4008 / 4009 | Holiday / weekly off / rest | 4021 / 4022 | Leave opening / closing balance |
| 4010 | Annual leave accrual | 4029 | Absent days |

### Net pay (9000): `NetPayWageTypeCalculator`
1. `PayrollRoundingService.ApplyRoundingAsync` rounds the register first.
2. `PayrollNetPayHelper.GetNetPayAsync` calculates `sum(Earning lines) - sum(Deduction lines)`, leaving out wage types with `DontImpactNetPay`. Provision lines are never counted.
3. The result is rounded to the digits from `GetNetPayRoundingDigitsAsync`.
4. On a regular run, negative net pay becomes 0. On a non-retro register, the shortfall becomes a 2011 `EmployeePayment` dated the 1st of next month.

Codes 11, 13 and 23 read net pay **mid-run** as a deduction limit, so `PayrollOrder` can change their amounts.

## 4. Security

### Payroll area security: the Run path has no such check
Nothing in this path checks whether the user may use a given payroll area.

- `RunPayrollEngine` receives only an area **name**. It checks that the name is not blank and that the area has no active run.
- `PayrollAreasAppService.GetAll` returns all the tenant's areas, with no per-user filter.
- No file in `HCMv3.Application/PayrollManagement` or `HCMv3.Core/PayrollManagement` uses `IRlsService` or `IEmployeeScopeProvider`.
- So anyone with the Run permission can run any payroll area in their tenant.

What does exist at area level is not user security:
- **One run per area:** `GetActiveRunAsync`, keyed by `BuildRunKey`.
- **Period state:** `PayrollControlRecordGuard`.
- **Payroll lock:** `PayrollLockGuard` blocks edits to payroll-sensitive records while an area is locked. The engine exempts itself with `ExemptCurrentUnitOfWork`.

**A related trap:** `PayrollAreasAppService` requires `Pages_PayrollManagement_PayrollAreas` on the whole class, and the screen's area dropdown calls it. A role with only the Payroll Engine permissions will likely get an authorization error on that dropdown, so grant both.

### Permissions
| When | Permission | Where |
|---|---|---|
| Open screen, status, candidates | `Pages_PayrollManagement_PayrollEngine` | `PayrollEngineAppService`, `PayrollRunSetupAppService` |
| Run, Stop, Clear, Abandon | `Pages_PayrollManagement_PayrollEngine_Run` | `PayrollEngineAppService` |
| Area dropdown | `Pages_PayrollManagement_PayrollAreas` | `PayrollAreasAppService` |

Permissions are checked **once**, when the run is queued. The job and the engine do not check them.

The daily `PayrollEngineAutorunBackgroundWorker` and Go-Live's `GoLivePayrollRunJob` are other ways into the engine. They were not traced in detail for this guide.

### Tenant isolation
1. The login token gives `AbpSession.TenantId`.
2. `RunPayrollEngine` calls `AbpSession.GetTenantId()`, which throws for a host user, and saves it in the job arguments.
3. The job restores it with `_session.Use(tenant, user)` and `_unitOfWorkManager.Current.SetTenantId(...)`.
4. Each batch opens a new unit of work and sets the tenant again (`ProcessEmployeesInBatchesAsync`, `PayrollEngineService.cs:484`).
5. All payroll entities checked (`PayrollArea`, `SalaryRegister`, `WageType`, `PayrollCalendar`, `PayrollControlRecord`, `PayrollLog`) are `IMustHaveTenant`. ABP's automatic data filter limits every repository query to the tenant, so the engine's queries do not mention `TenantId`.
6. New rows get the tenant from the session. `PayrollRegisterStore` copies it from the register onto each line.

The error "Can not set TenantId to 0 for IMustHaveTenant entities" means a save happened after the tenant scope ended. The job's comment explains this.

`WageType.IsSecured` is not applied by the engine. Of the code searched, `NonPayrollWageTypeSelector` is what applies it.

## 5. Where to look when a case comes in

**First, find the result:**

| Data | What it tells you |
|---|---|
| `EngineRun`, `EngineRunEmployee` | This run's status and each employee's message. Trust these first. |
| `PayrollLog` | Same message per employee, including failures |
| `SalaryRegister` | Header: `ForPeriod`, `InPeriod`, run type, result type |
| `SalaryRegisterDetail` | Rate, Number, Amount per wage type |
| `SalaryRegisterDaysDetail` | Day breakdown of a line |
| `EmployeePayrollStatus` | `AccountedTo`, `EarliestMasterDataChange`, `NextTimeEvaluationFrom` |
| `SimulationSalaryRegister*` | Simulation results, separate from live |

**Then match the symptom:**

| Symptom | Check |
|---|---|
| Queued but no progress ever | ABP's background jobs table and the Web.Host log. Search for "PayrollEngine run failed" |
| Run fails at once | Section 2D, then the progress row's message |
| Employee missing, no error | Joining date or contract skip, inactive status, or area resolver (2E, 2F) |
| "Error in calculating WageType 'X'" | The calculator for X (section 3). The message before it is the real cause |
| Wage type line missing | Is it active? Wage type exception? Hold? Not returned from leave? Zero amount? |
| A calculated wage type shows the wrong amount | Does a payment row exist for it? Arm 3 wins, so its calculator never runs |
| Basic pay wrong | Day counts on the register (such as 4014, 4015), `WageType.BillingMethod`, `FixedDays`, `ProrateMethod`, and `EmployeeBasicPayCalculationService` |
| Unexpected extra registers | `EarliestMasterDataChange` or `AccountedTo` caused retro months (2G) |
| Arrear wrong | Compare with the earlier register for the same `ForPeriod`, then `PayrollArrearCalculationService` |
| Provision wrong | `ProvisionCalculationGates`, the `LeaveProvisionAsPerCurrentSalary` setting, then the provision service |
| Net pay wrong | Sum the lines yourself using `BillingType` and `DontImpactNetPay`. A rounding difference points to `PayrollRoundingService` |
| Net pay is 0 | It was probably negative. Look for a 2011 payment next month |
| Off-cycle ignores a hold | By design: off-cycle runs pass all hold flags as false |
| Deduction smaller than expected | Codes 11, 13 and 23 are limited by net pay at that point in `PayrollOrder` |
| Time Engine error during payroll | Autorun is on. See `TimeLog` for the employee |

## 6. Traps found while reading

These come from reading the code, not from a failing case, so confirm them before relying on them.

1. **A failed employee can keep a partial register.** The employee's error is caught inside the batch, and the batch still commits. Lines deleted and written before the error appear to stay. Treat a failed employee's register as unreliable until a clean re-run.
2. **`ExecutionLog` totals are not per run.** `FinalizeExecutionLogAsync` counts all `PayrollLog` rows for the tenant. Legacy emptied that table before each run, and the code read here does not. One old failure can show every later run as PARTIAL, and one old stop flag as ABORTED. Use `EngineRun` instead.
3. **Air ticket pay and violation deduction have no calculator class.** Only `LoanRecoveryDeductionWageTypeCalculator` and `TravelPerDiemPayWageTypeCalculator` implement the master-table route. Comments mention `TicketType` and `DisciplinaryType` as legacy sources. `AbsenceViolationService` mentions the deduction and was not traced further. Check this if either amount is missing.
4. **Employee codes bypass the area** when autorun is off (2E). A code from another area still runs, and that employee's own control record is what gets checked.
5. **Odd behaviour is often deliberate.** Payroll follows legacy as-is, and class comments list the preserved quirks. Read the comment at the top of the calculator before calling something a bug.
6. **Zero usually deletes.** `PayrollRegisterStore.SaveLineAsync` removes a zero line by default. Basic pay and 9000 keep theirs.
