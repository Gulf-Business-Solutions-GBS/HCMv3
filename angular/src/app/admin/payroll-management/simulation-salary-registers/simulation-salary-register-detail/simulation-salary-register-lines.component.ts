import { Component, inject, input, viewChild } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    BillingType,
    GetAllSimulationSalaryRegisterDetailsInput,
    SimulationSalaryRegisterDetailDto,
    SimulationSalaryRegisterDetailsServiceProxy,
} from '@shared/service-proxies/service-proxies';
import { LazyLoadEvent } from 'primeng/api';
import { Paginator, PaginatorModule } from 'primeng/paginator';
import { Table, TableModule } from 'primeng/table';
import { finalize } from 'rxjs/operators';
import { BusyIfDirective } from '@shared/utils/busy-if.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { SimulationSalaryRegisterDaysLinesComponent } from './simulation-salary-register-days-lines.component';

/** Technical wage type code of Net Pay (backend PayrollEngineModels NetPay). */
const NET_PAY_WAGE_TYPE_CODE = '9000';

/**
 * The wage type lines of one simulation salary register, read-only, in payslip order (the backend's default
 * sort), styled as the Salary Register lines. Each line expands to its Days Detail (legacy DaysDetail tab).
 */
@Component({
    selector: 'simulationSalaryRegisterLines',
    templateUrl: './simulation-salary-register-lines.component.html',
    styleUrl: '../../salary-registers/salary-register-detail/salary-register-lines.component.css',
    imports: [
        BusyIfDirective,
        TableModule,
        PaginatorModule,
        DecimalPipe,
        LocalizePipe,
        SimulationSalaryRegisterDaysLinesComponent,
    ],
})
export class SimulationSalaryRegisterLinesComponent extends AppComponentBase {
    private _detailsService = inject(SimulationSalaryRegisterDetailsServiceProxy);

    readonly simulationSalaryRegisterId = input.required<number>();

    readonly dataTable = viewChild<Table>('dataTable');
    readonly paginator = viewChild<Paginator>('paginator');

    readonly canSeeDays = this.permission.isGranted('Pages.PayrollManagement.SimulationSalaryRegisterDaysDetails');

    /** Same legacy row colours as the Salary Register lines (CustomizeAppearanceController). */
    rowClass(record: SimulationSalaryRegisterDetailDto): string {
        if (record.wageTypeCode === NET_PAY_WAGE_TYPE_CODE) {
            return 'sr-line-net-pay';
        }
        if (record.dontImpactNetPay) {
            return '';
        }
        if (record.billingType === BillingType.Earning) {
            return 'sr-line-earning';
        }
        if (record.billingType === BillingType.Deduction) {
            return 'sr-line-deduction';
        }
        return '';
    }

    // No getRecords() in ngOnInit: the PrimeNG table's (onLazyLoad) triggers the first load.

    getRecords(event?: LazyLoadEvent): void {
        if (this.primengTableHelper.shouldResetPaging(event)) {
            this.paginator().changePage(0);
            return;
        }

        this.primengTableHelper.showLoadingIndicator();

        this._detailsService
            .getAll(
                new GetAllSimulationSalaryRegisterDetailsInput({
                    simulationSalaryRegisterId: this.simulationSalaryRegisterId(),
                    sorting: this.primengTableHelper.getSorting(this.dataTable()),
                    maxResultCount: this.primengTableHelper.getMaxResultCount(this.paginator(), event),
                    skipCount: this.primengTableHelper.getSkipCount(this.paginator(), event),
                })
            )
            .pipe(finalize(() => this.primengTableHelper.hideLoadingIndicator()))
            .subscribe((result) => {
                this.primengTableHelper.totalRecordsCount.set(result.totalCount);
                this.primengTableHelper.records.set(result.items);
                this.primengTableHelper.hideLoadingIndicator();
            });
    }
}
