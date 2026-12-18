import { Component, computed, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    CreateOrEditTravelCancellationRequestDto,
    GetAllSimpleLookupsInput,
    SimpleLookupDto,
    TravelCancelReasonsServiceProxy,
    TravelCancellationRequestsServiceProxy,
    TravelForCancellationLookupDto,
} from '@shared/service-proxies/service-proxies';
import { ModalDirective } from 'ngx-bootstrap/modal';
import { finalize } from 'rxjs/operators';
import { AppBsModalDirective } from '@shared/common/appBsModal/app-bs-modal.directive';
import { FormsModule } from '@angular/forms';
import { ValidationMessagesComponent } from '@shared/utils/validation-messages.component';
import { ButtonBusyDirective } from '@shared/utils/button-busy.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { LuxonFormatPipe } from '@shared/utils/luxon-format.pipe';
import { RecordDirectlyCheckComponent } from '@app/shared/common/record-directly/record-directly-check.component';

/**
 * Legacy "Travel Desk Cancellation Request" form: pick the trip, and its employee, applicant, travel type
 * and dates show read-only; then the request comments.
 */
@Component({
    selector: 'createOrEditTravelCancellationRequestModal',
    templateUrl: './create-or-edit-travel-cancellation-request-modal.component.html',
    imports: [
        RecordDirectlyCheckComponent,
        AppBsModalDirective,
        FormsModule,
        ValidationMessagesComponent,
        ButtonBusyDirective,
        LocalizePipe,
        LuxonFormatPipe,
    ],
})
export class CreateOrEditTravelCancellationRequestModalComponent extends AppComponentBase {
    private _service = inject(TravelCancellationRequestsServiceProxy);
    private _cancelReasonsService = inject(TravelCancelReasonsServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly record = signal<CreateOrEditTravelCancellationRequestDto>(new CreateOrEditTravelCancellationRequestDto());
    readonly travels = signal<TravelForCancellationLookupDto[]>([]);
    readonly cancelReasons = signal<SimpleLookupDto[]>([]);

    /** The trip being cancelled; its fields are shown read-only. */
    readonly selectedTravel = computed(() => this.travels().find((t) => t.id === this.record().travelId));

    show(id?: number): void {
        this.active.set(true);

        this._cancelReasonsService
            .getAll(
                new GetAllSimpleLookupsInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                })
            )
            .subscribe((result) => this.cancelReasons.set(result.items));

        if (!id) {
            this.record.set(new CreateOrEditTravelCancellationRequestDto());
            this._service.getTravelsForLookup().subscribe((result) => {
                this.travels.set(result.items);
                this.modal().show();
            });
        } else {
            // The trip of an existing request cannot be changed, so it is the only one in the list.
            this._service.getTravelCancellationRequestForEdit(id).subscribe((result) => {
                this.record.set(result.travelCancellationRequest);
                this.travels.set(result.travel ? [result.travel] : []);
                this.modal().show();
            });
        }
    }

    onShown(): void {
        document.getElementById('TravelCancellationRequest_TravelId')?.focus();
    }

    travelLabel(travel: TravelForCancellationLookupDto): string {
        const who = travel.employeeFullNameEn
            ? `${travel.employeeCode} - ${travel.employeeFullNameEn}`
            : travel.applicantFullNameEn;
        return `${travel.code} - ${who}`;
    }

    employeeText(): string {
        const travel = this.selectedTravel();
        return travel?.employeeFullNameEn ? `${travel.employeeCode} - ${travel.employeeFullNameEn}` : '';
    }

    save(): void {
        this.saving.set(true);
        this._service
            .createOrEdit(this.record())
            .pipe(finalize(() => this.saving.set(false)))
            .subscribe(() => {
                this.notify.info(this.l('SavedSuccessfully'));
                this.close();
                this.modalSave.emit();
            });
    }

    close(): void {
        this.active.set(false);
        this.modal().hide();
    }

    updateField(field: keyof CreateOrEditTravelCancellationRequestDto, value: any): void {
        const current = this.record();
        (current as any)[field] = value;
        const next = new CreateOrEditTravelCancellationRequestDto();
        Object.assign(next, current);
        this.record.set(next);
    }
}
