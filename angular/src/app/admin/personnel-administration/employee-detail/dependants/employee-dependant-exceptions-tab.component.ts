import { Component, effect, inject, input, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    EmployeeDependantExceptionDto,
    EmployeeDependantExceptionsServiceProxy,
    ExceptionBenefitType,
    GetAllEmployeeDependantExceptionsInput,
} from '@shared/service-proxies/service-proxies';
import { TableModule } from 'primeng/table';
import { finalize } from 'rxjs/operators';
import { BusyIfDirective } from '@shared/utils/busy-if.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { PermissionPipe } from '@shared/common/pipes/permission.pipe';
import { LuxonFormatPipe } from '@shared/utils/luxon-format.pipe';
import { CreateOrEditEmployeeDependantExceptionModalComponent } from '../../employee-dependant-exceptions/create-or-edit-employee-dependant-exception-modal.component';

/**
 * A dependant's exceptions as a grid under the dependant -- the way legacy (LHRMS) showed its aggregated
 * Exception collection on the dependant form. Reuses the stand-alone exception dialog with the dependant fixed,
 * so the rules are exactly its own. Shows only to a user who may see exceptions.
 *
 * Must not be placed inside another form: the dialog it opens carries a form of its own.
 */
@Component({
    selector: 'employeeDependantExceptionsTab',
    templateUrl: './employee-dependant-exceptions-tab.component.html',
    imports: [
        BusyIfDirective,
        TableModule,
        LocalizePipe,
        PermissionPipe,
        LuxonFormatPipe,
        CreateOrEditEmployeeDependantExceptionModalComponent,
    ],
})
export class EmployeeDependantExceptionsTabComponent extends AppComponentBase {
    private _service = inject(EmployeeDependantExceptionsServiceProxy);

    readonly dependantId = input<number>();

    /**
     * For a dependant not saved yet: saves it and gives its id, or undefined if it could not be saved. Called
     * when "Create new" is pressed before the dependant was saved, as legacy let rows be added first.
     */
    readonly ensureDependant = input<() => Promise<number | undefined>>();

    readonly changed = output<void>();

    readonly exceptionModal = viewChild<CreateOrEditEmployeeDependantExceptionModalComponent>('exceptionModal');

    readonly exceptions = signal<EmployeeDependantExceptionDto[]>([]);
    readonly loading = signal<boolean>(false);

    constructor() {
        super();
        effect(() => {
            if (this.dependantId()) {
                this.load();
            } else {
                this.exceptions.set([]);
            }
        });
    }

    load(): void {
        const dependantId = this.dependantId();
        if (!dependantId || !this.permission.isGranted('Pages.PersonnelAdministration.EmployeeDependantExceptions')) {
            return;
        }

        this.loading.set(true);
        this._service
            .getAll(
                new GetAllEmployeeDependantExceptionsInput({
                    employeeDependantId: dependantId,
                    sorting: 'StartDate DESC',
                    maxResultCount: 1000,
                    skipCount: 0,
                })
            )
            .pipe(finalize(() => this.loading.set(false)))
            .subscribe((result) => this.exceptions.set(result.items));
    }

    benefitTypeName(value: ExceptionBenefitType): string {
        const name = ExceptionBenefitType[value];
        return name ? this.l(name) : '';
    }

    async create(): Promise<void> {
        const dependantId = this.dependantId() ?? (await this.ensureDependant()?.());
        if (dependantId) {
            this.exceptionModal()?.show(undefined, dependantId);
        }
    }

    edit(record: EmployeeDependantExceptionDto): void {
        this.exceptionModal()?.show(record.id, this.dependantId());
    }

    delete(record: EmployeeDependantExceptionDto): void {
        this.message.confirm(this.l('AreYouSure'), this.l('AreYouSure'), (isConfirmed) => {
            if (isConfirmed) {
                this._service.delete(record.id).subscribe(() => {
                    this.notify.success(this.l('SuccessfullyDeleted'));
                    this.onSaved();
                });
            }
        });
    }

    onSaved(): void {
        this.load();
        this.changed.emit();
    }
}
