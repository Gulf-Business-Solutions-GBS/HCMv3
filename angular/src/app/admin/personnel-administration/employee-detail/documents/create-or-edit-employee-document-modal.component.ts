import { Component, computed, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    CreateOrEditEmployeeDocumentDto,
    DocumentTypesServiceProxy,
    EmployeeDocumentsServiceProxy,
    GetAllDocumentTypesInput,
    DocumentTypeDto,
    DocumentPlacesServiceProxy,
    GetAllSimpleLookupsInput,
    GetEmployeeDocumentEmployeesInput,
    SimpleLookupDto,
} from '@shared/service-proxies/service-proxies';
import { ModalDirective } from 'ngx-bootstrap/modal';
import { firstValueFrom } from 'rxjs';
import { AppBsModalDirective } from '@shared/common/appBsModal/app-bs-modal.directive';
import { FormsModule } from '@angular/forms';
import { ValidationMessagesComponent } from '@shared/utils/validation-messages.component';
import { ButtonBusyDirective } from '@shared/utils/button-busy.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { DateTime } from 'luxon';
import { SelectModule } from 'primeng/select';
import { AttachmentsComponent } from '@app/shared/common/attachments/attachments.component';
import { DateInputDirective } from '@shared/common/dates/date-input.directive';
import { RecordDirectlyCheckComponent } from '@app/shared/common/record-directly/record-directly-check.component';

@Component({
    selector: 'createOrEditEmployeeDocumentModal',
    templateUrl: './create-or-edit-employee-document-modal.component.html',
    imports: [
        RecordDirectlyCheckComponent,
        DateInputDirective,
        AppBsModalDirective,
        FormsModule,
        ValidationMessagesComponent,
        ButtonBusyDirective,
        LocalizePipe,
        AttachmentsComponent,
        SelectModule,
    ],
})
export class CreateOrEditEmployeeDocumentModalComponent extends AppComponentBase {
    private _service = inject(EmployeeDocumentsServiceProxy);
    private _documentTypesService = inject(DocumentTypesServiceProxy);
    private _documentPlacesService = inject(DocumentPlacesServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    /** Files chosen for a document that is not saved yet; attached once the save returns its id. */
    readonly pendingAttachments = viewChild<AttachmentsComponent>('pendingAttachments');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly record = signal<CreateOrEditEmployeeDocumentDto>(new CreateOrEditEmployeeDocumentDto());
    readonly documentTypes = signal<DocumentTypeDto[]>([]);
    readonly documentPlaces = signal<SimpleLookupDto[]>([]);

    /** True when opened from the all-employees list, so the employee is chosen in the dialog. */
    readonly choosesEmployee = signal<boolean>(false);
    readonly employees = signal<SimpleLookupDto[]>([]);
    readonly employeeOptions = computed(() =>
        this.employees().map((e) => ({ id: e.id, label: [e.code, e.nameEn].filter((part) => !!part).join(' - ') }))
    );

    /**
     * @param employeeId whose document this is, or undefined to choose the employee in the dialog.
     * @param id the document to edit, or omitted to add one.
     */
    show(employeeId: number | undefined, id?: number): void {
        this.choosesEmployee.set(!employeeId);
        this.active.set(true);
        if (!employeeId) {
            this.loadEmployees();
        }

        this._documentTypesService
            .getAll(
                new GetAllDocumentTypesInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                    onlyLetterTypes: false,
                })
            )
            .subscribe((result) => this.documentTypes.set(result.items));

        this._documentPlacesService
            .getAll(
                new GetAllSimpleLookupsInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                })
            )
            .subscribe((result) => this.documentPlaces.set(result.items));

        if (!id) {
            const record = new CreateOrEditEmployeeDocumentDto();
            record.employeeId = employeeId;
            this.record.set(record);
            this.modal().show();
        } else {
            this._service.getEmployeeDocumentForEdit(id).subscribe((result) => {
                this.record.set(result.employeeDocument);
                this.employees.set(
                    this.withEmployee(
                        this.employees(),
                        new SimpleLookupDto({
                            id: result.employeeDocument.employeeId,
                            code: result.employeeCode,
                            nameEn: result.employeeFullNameEn,
                            nameAr: undefined,
                        })
                    )
                );
                this.modal().show();
            });
        }
    }

    private loadEmployees(): void {
        this._service
            .getEmployeesForLookup(new GetEmployeeDocumentEmployeesInput({ filter: undefined }))
            .subscribe((result) => {
                const current = this.employees().find((e) => e.id === this.record().employeeId);
                this.employees.set(current ? this.withEmployee(result.items, current) : result.items);
            });
    }

    /** The document's own employee stays selectable even if the lookup has not come back yet. */
    private withEmployee(items: SimpleLookupDto[], employee: SimpleLookupDto): SimpleLookupDto[] {
        return items.some((e) => e.id === employee.id) ? items : [employee, ...items];
    }

    onShown(): void {
        const focusId = this.choosesEmployee() ? 'EmployeeDocument_EmployeeId' : 'EmployeeDocument_DocumentTypeId';
        document.getElementById(focusId)?.focus();
    }

    async save(): Promise<void> {
        this.saving.set(true);
        try {
            const id = await firstValueFrom(this._service.createOrEdit(this.record()));

            // Attached before closing, which destroys the component holding the files. A file that fails is
            // reported by the component and skipped; the document itself is already saved.
            await this.pendingAttachments()?.attachPending(id);

            this.notify.info(this.l('SavedSuccessfully'));
            this.close();
            this.modalSave.emit();
        } catch {
            // The server's message is already shown by the global error handler.
        } finally {
            this.saving.set(false);
        }
    }

    close(): void {
        this.active.set(false);
        this.modal().hide();
    }

    updateField(field: keyof CreateOrEditEmployeeDocumentDto, value: any): void {
        const current = this.record();
        (current as any)[field] = value;
        const next = new CreateOrEditEmployeeDocumentDto();
        Object.assign(next, current);
        this.record.set(next);
    }

    updateDateField(field: 'issueDate' | 'expiryDate', value: string): void {
        this.updateField(field, value ? DateTime.fromISO(value) : (undefined as any));
    }
}
