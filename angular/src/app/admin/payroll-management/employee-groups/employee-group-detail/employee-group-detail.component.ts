import { Component, OnInit, computed, inject, signal, viewChild } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormsModule, NgForm } from '@angular/forms';
import { appModuleAnimation } from '@shared/animations/routerTransition';
import { AppComponentBase } from '@shared/common/app-component-base';
import { CreateOrEditEmployeeGroupDto, EmployeeGroupsServiceProxy, Unit } from '@shared/service-proxies/service-proxies';
import { finalize } from 'rxjs/operators';
import { SubHeaderComponent } from '@app/shared/common/sub-header/sub-header.component';
import { BreadcrumbStep, RecordBreadcrumbComponent } from '@app/shared/common/breadcrumb/record-breadcrumb.component';
import { BusyIfDirective } from '@shared/utils/busy-if.directive';
import { ButtonBusyDirective } from '@shared/utils/button-busy.directive';
import { ValidationMessagesComponent } from '@shared/utils/validation-messages.component';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { EmployeeSubGroupsComponent } from '../../employee-sub-groups/employee-sub-groups.component';

/**
 * One salary profile, laid out like the legacy EmployeeGroup detail view: its own fields edited in place
 * (Code, names | indemnity maximum) and its grades below.
 */
@Component({
    templateUrl: './employee-group-detail.component.html',
    animations: [appModuleAnimation()],
    imports: [
        FormsModule,
        SubHeaderComponent,
        RecordBreadcrumbComponent,
        BusyIfDirective,
        ButtonBusyDirective,
        ValidationMessagesComponent,
        LocalizePipe,
        EmployeeSubGroupsComponent,
    ],
})
export class EmployeeGroupDetailComponent extends AppComponentBase implements OnInit {
    private _route = inject(ActivatedRoute);
    private _router = inject(Router);
    private _employeeGroupsService = inject(EmployeeGroupsServiceProxy);

    readonly profileForm = viewChild<NgForm>('profileForm');

    readonly employeeGroupId = signal<number | undefined>(undefined);
    readonly record = signal<CreateOrEditEmployeeGroupDto | undefined>(undefined);
    /** The saved title, so the heading does not change while the name is being typed. */
    readonly title = signal<string>('');
    readonly loading = signal<boolean>(false);
    readonly saving = signal<boolean>(false);

    readonly canEdit = this.permission.isGranted('Pages.PayrollManagement.EmployeeGroups.Edit');
    readonly canSeeSubGroups = this.permission.isGranted('Pages.PayrollManagement.EmployeeSubGroups');

    readonly units = [
        { value: Unit.Day, name: 'Day' },
        { value: Unit.Month, name: 'Month' },
    ];

    readonly breadcrumb = computed<BreadcrumbStep[]>(() => {
        const steps: BreadcrumbStep[] = [{ label: 'EmployeeGroups', isKey: true, route: '/app/admin/employee-groups' }];
        if (this.title()) {
            steps.push({ label: this.title() });
        }
        return steps;
    });

    ngOnInit(): void {
        this._route.paramMap.subscribe((params) => {
            const id = Number(params.get('id'));
            if (id) {
                this.employeeGroupId.set(id);
                this.load(id);
            }
        });
    }

    load(id: number): void {
        this.loading.set(true);
        this._employeeGroupsService
            .getEmployeeGroupForEdit(id)
            .pipe(finalize(() => this.loading.set(false)))
            .subscribe((result) => {
                const group = result.employeeGroup;
                this.record.set(group);
                this.title.set(`${group.code} - ${group.nameEn}`);
            });
    }

    formValid(): boolean {
        return !!this.profileForm()?.form.valid;
    }

    /** Save keeps the page open, as legacy Save did; Save & Close returns to the list. */
    save(close: boolean): void {
        const record = this.record();
        if (!record || !this.formValid()) {
            return;
        }

        this.saving.set(true);
        this._employeeGroupsService
            .createOrEdit(record)
            .pipe(finalize(() => this.saving.set(false)))
            .subscribe(() => {
                this.notify.info(this.l('SavedSuccessfully'));
                if (close) {
                    this.goBack();
                } else {
                    this.load(record.id);
                }
            });
    }

    /** Legacy NameEn setter: a blank Arabic name takes the English name once it is typed. */
    mirrorNameAr(): void {
        const current = this.record();
        if (current?.nameEn && !current.nameAr) {
            this.updateField('nameAr', current.nameEn);
        }
    }

    updateField(field: keyof CreateOrEditEmployeeGroupDto, value: any): void {
        const next = new CreateOrEditEmployeeGroupDto();
        Object.assign(next, this.record());
        (next as any)[field] = value;
        this.record.set(next);
    }

    goBack(): void {
        this._router.navigate(['/app/admin/employee-groups']);
    }
}
