import { Component, OnInit, inject, input, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    GetAllSimulationSalaryRegisterDaysDetailsInput,
    SimulationSalaryRegisterDaysDetailDto,
    SimulationSalaryRegisterDaysDetailsServiceProxy,
} from '@shared/service-proxies/service-proxies';
import { finalize } from 'rxjs/operators';
import { BusyIfDirective } from '@shared/utils/busy-if.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { LuxonFormatPipe } from '@shared/utils/luxon-format.pipe';

/** Most days lines one wage type line can have (one per day of a period, a few periods). Not paged. */
const MAX_DAYS_LINES = 1000;

/**
 * Days Detail of one simulation register line, read-only, shown when the line is expanded on the register page.
 * Legacy SimulationSalaryRegisterDetail.DaysDetail columns: Period, Rate, Number, Amount.
 */
@Component({
    selector: 'simulationSalaryRegisterDaysLines',
    templateUrl: './simulation-salary-register-days-lines.component.html',
    imports: [BusyIfDirective, DecimalPipe, LocalizePipe, LuxonFormatPipe],
})
export class SimulationSalaryRegisterDaysLinesComponent extends AppComponentBase implements OnInit {
    private _daysService = inject(SimulationSalaryRegisterDaysDetailsServiceProxy);

    readonly simulationSalaryRegisterDetailId = input.required<number>();

    readonly records = signal<SimulationSalaryRegisterDaysDetailDto[]>([]);
    readonly loading = signal<boolean>(false);

    // A plain table, not a lazy PrimeNG one, so the first load is started here.
    ngOnInit(): void {
        this.loading.set(true);
        this._daysService
            .getAll(
                new GetAllSimulationSalaryRegisterDaysDetailsInput({
                    simulationSalaryRegisterDetailId: this.simulationSalaryRegisterDetailId(),
                    sorting: undefined,
                    maxResultCount: MAX_DAYS_LINES,
                    skipCount: 0,
                })
            )
            .pipe(finalize(() => this.loading.set(false)))
            .subscribe((result) => this.records.set(result.items));
    }
}
