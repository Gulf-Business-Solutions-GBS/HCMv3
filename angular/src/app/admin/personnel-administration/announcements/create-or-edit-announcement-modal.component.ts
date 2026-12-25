import { Component, computed, inject, output, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ModalDirective } from 'ngx-bootstrap/modal';
import { SelectModule } from 'primeng/select';
import { EditorModule } from 'primeng/editor';
import { firstValueFrom } from 'rxjs';
import { DateTime } from 'luxon';
import { AppComponentBase } from '@shared/common/app-component-base';
import { AppBsModalDirective } from '@shared/common/appBsModal/app-bs-modal.directive';
import { ButtonBusyDirective } from '@shared/utils/button-busy.directive';
import { ValidationMessagesComponent } from '@shared/utils/validation-messages.component';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { DateInputDirective } from '@shared/common/dates/date-input.directive';
import { AttachmentsComponent } from '@app/shared/common/attachments/attachments.component';
import { CreateOrEditNewsDto, GetNewsLookupsOutput, NewsServiceProxy } from '@shared/service-proxies/service-proxies';

/** Legacy AfterConstruction: an announcement starts today and stays open-ended. */
const OPEN_END_DATE = '9999-12-31';

/**
 * Post or amend an announcement, laid out as legacy (LHRMS) News_DetailView.
 *
 * <p>The organization units offered are those of the chosen organization unit type, as in legacy. Email Setup is
 * shown but not chosen: emails go out from the tenant's own email settings.</p>
 */
import { NameArFromNameEnDirective } from '@shared/utils/name-ar-from-name-en.directive';

@Component({
    selector: 'createOrEditAnnouncementModal',
    templateUrl: './create-or-edit-announcement-modal.component.html',
    imports: [
        NameArFromNameEnDirective,
        DateInputDirective,
        AppBsModalDirective,
        FormsModule,
        ButtonBusyDirective,
        ValidationMessagesComponent,
        LocalizePipe,
        SelectModule,
        EditorModule,
        AttachmentsComponent,
    ],
})
export class CreateOrEditAnnouncementModalComponent extends AppComponentBase {
    private _newsService = inject(NewsServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly attachments = viewChild(AttachmentsComponent);
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly announcement = signal<CreateOrEditNewsDto>(new CreateOrEditNewsDto());
    readonly lookups = signal<GetNewsLookupsOutput | undefined>(undefined);

    private readonly isArabic = abp.localization.currentLanguage.name?.startsWith('ar') ?? false;

    readonly newsTypeOptions = computed(() => this.toOptions(this.lookups()?.newsTypes));
    readonly unitTypeOptions = computed(() => this.toOptions(this.lookups()?.organizationUnitTypes));
    readonly unitOptions = computed(() => {
        const typeId = this.announcement().organizationUnitTypeId;
        return this.toOptions(this.lookups()?.organizationUnits?.filter((u) => u.organizationUnitTypeId === typeId));
    });

    readonly isDateRangeInvalid = computed(() => {
        const { issueDate, expiryDate } = this.announcement();
        return !!issueDate && !!expiryDate && issueDate > expiryDate;
    });

    show(id?: number): void {
        this._newsService.getNewsLookups().subscribe((result) => this.lookups.set(result));

        if (!id) {
            const item = new CreateOrEditNewsDto();
            item.issueDate = DateTime.local().startOf('day');
            item.expiryDate = DateTime.fromISO(OPEN_END_DATE);
            item.sendNotification = false;
            item.sendEmail = false;
            this.open(item);
            return;
        }

        this._newsService.getNewsForEdit(id).subscribe((result) => this.open(result.news));
    }

    private open(item: CreateOrEditNewsDto): void {
        this.announcement.set(item);
        this.active.set(true);
        this.modal().show();
    }

    async save(): Promise<void> {
        this.saving.set(true);
        try {
            const isNew = !this.announcement().id;
            const id = await firstValueFrom(this._newsService.createOrEdit(this.announcement()));
            if (isNew) {
                // Files chosen on a new announcement wait in the browser until it has an id to belong to.
                await this.attachments()?.attachPending(id);
            }
            this.notify.info(this.l('SavedSuccessfully'));
            this.close();
            this.modalSave.emit();
        } catch {
            // The server's message has already been shown; the form stays open with what was typed.
        } finally {
            this.saving.set(false);
        }
    }

    close(): void {
        this.active.set(false);
        this.modal().hide();
    }

    onUnitTypeChange(typeId: number): void {
        this.updateField('organizationUnitTypeId', typeId);

        if (!this.unitOptions().some((u) => u.id === this.announcement().organizationUnitId)) {
            this.updateField('organizationUnitId', undefined);
        }
    }

    updateField(field: keyof CreateOrEditNewsDto, value: any): void {
        const next = new CreateOrEditNewsDto();
        Object.assign(next, this.announcement());
        (next as any)[field] = value ?? undefined;
        this.announcement.set(next);
    }

    updateDateField(field: 'issueDate' | 'expiryDate', value: string): void {
        this.updateField(field, value ? DateTime.fromISO(value) : undefined);
    }

    private toOptions(
        items: { id: number; nameEn?: string; nameAr?: string }[] | undefined
    ): { id: number; label: string }[] {
        return (items ?? []).map((i) => ({
            id: i.id,
            label: (this.isArabic && i.nameAr) || i.nameEn || '',
        }));
    }
}
