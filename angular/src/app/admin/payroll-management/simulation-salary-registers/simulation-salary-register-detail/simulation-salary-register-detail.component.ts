import { Component, OnInit, computed, inject, signal, viewChild } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { appModuleAnimation } from '@shared/animations/routerTransition';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    SimulationSalaryRegisterDto,
    SimulationSalaryRegistersServiceProxy,
} from '@shared/service-proxies/service-proxies';
import { DateTime } from 'luxon';
import { finalize } from 'rxjs/operators';
import { SubHeaderComponent } from '@app/shared/common/sub-header/sub-header.component';
import { BusyIfDirective } from '@shared/utils/busy-if.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { LuxonFormatPipe } from '@shared/utils/luxon-format.pipe';
import { CreateOrEditSimulationSalaryRegisterModalComponent } from '../create-or-edit-simulation-salary-register-modal.component';
import { SimulationSalaryRegisterLinesComponent } from './simulation-salary-register-lines.component';
import { HelpPageDirective } from '@app/shared/help/help-page.directive';

/**
 * One simulation salary register, laid out like the Salary Register page: the header read-only (Edit opens the
 * usual dialog) and the wage type lines below it, read-only (payroll engine simulation output), each line
 * expanding to its Days Detail.
 */
@Component({
    templateUrl: './simulation-salary-register-detail.component.html',
    animations: [appModuleAnimation()],
    imports: [
        HelpPageDirective,
        SubHeaderComponent,
        BusyIfDirective,
        CreateOrEditSimulationSalaryRegisterModalComponent,
        SimulationSalaryRegisterLinesComponent,
        LocalizePipe,
        LuxonFormatPipe,
    ],
})
export class SimulationSalaryRegisterDetailComponent extends AppComponentBase implements OnInit {
    private _route = inject(ActivatedRoute);
    private _router = inject(Router);
    private _registersService = inject(SimulationSalaryRegistersServiceProxy);

    readonly editModal = viewChild<CreateOrEditSimulationSalaryRegisterModalComponent>('editModal');

    readonly registerId = signal<number | undefined>(undefined);
    readonly register = signal<SimulationSalaryRegisterDto | undefined>(undefined);
    readonly loading = signal<boolean>(false);

    /** Legacy caption, e.g. "5363 Reg(Jun-2024)", with "Retro(May-2024)" when for and in period differ. */
    readonly title = computed(() => {
        const register = this.register();
        if (!register?.employeeCode) {
            return this.l('SimulationSalaryRegisters');
        }
        const run = register.payrollRunType === 0 ? this.l('Regular') : this.l('OffCycle');
        const month = (d: DateTime) => d?.toFormat('MMM-yyyy');
        const retro =
            register.forPeriod && register.inPeriod && !register.forPeriod.hasSame(register.inPeriod, 'day')
                ? ` ${this.l('Retro')}(${month(register.forPeriod)})`
                : '';
        return `${this.l('SimulationSalaryRegisters')} - ${register.employeeCode} ${run} (${month(register.inPeriod)})${retro}`;
    });

    readonly canEdit = this.permission.isGranted('Pages.PayrollManagement.SimulationSalaryRegisters.Edit');
    readonly canSeeLines = this.permission.isGranted('Pages.PayrollManagement.SimulationSalaryRegisterDetails');

    ngOnInit(): void {
        this._route.paramMap.subscribe((params) => {
            const id = Number(params.get('id'));
            if (id) {
                this.registerId.set(id);
                this.load(id);
            }
        });
    }

    load(id: number): void {
        this.loading.set(true);
        this._registersService
            .getSimulationSalaryRegister(id)
            .pipe(finalize(() => this.loading.set(false)))
            .subscribe((result) => this.register.set(result));
    }

    edit(): void {
        if (this.canEdit && this.registerId()) {
            this.editModal().show(this.registerId());
        }
    }

    reload(): void {
        if (this.registerId()) {
            this.load(this.registerId());
        }
    }

    goBack(): void {
        this._router.navigate(['/app/admin/simulation-salary-registers']);
    }

    employeeText(register: SimulationSalaryRegisterDto): string {
        return [register.employeeCode, register.employeeName].filter((part) => !!part).join(' - ');
    }

    payrollResultTypeKey(value: number | undefined): string {
        return value === 0 ? 'Current' : value === 1 ? 'Last' : 'Archive';
    }
}
