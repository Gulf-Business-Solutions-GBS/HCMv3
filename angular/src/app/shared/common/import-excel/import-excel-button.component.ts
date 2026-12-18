import { Component, inject, input, signal, viewChild } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { AppComponentBase } from '@shared/common/app-component-base';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import {
    BulkImportExportServiceProxy,
    ImportExcelInput,
    ImportExcelOutput,
    ImportExcelTemplateInput,
} from '@shared/service-proxies/service-proxies';
import { ModalDirective } from 'ngx-bootstrap/modal';
import { finalize } from 'rxjs/operators';
import { AppBsModalDirective } from '@shared/common/appBsModal/app-bs-modal.directive';
import { ButtonBusyDirective } from '@shared/utils/button-busy.directive';
import { IMPORT_EXCEL_ENTITIES, IMPORT_EXCEL_RELOAD_URL } from './import-excel.entities';

/**
 * The "Import Excel" button of a list screen, with its popup.
 *
 * Ported from legacy HCM10.Module/Controllers/Import/ImportExcelController: a list-view action opening a
 * popup that holds only the file (Save / Close), then a status popup with Module Name, Total Records,
 * Successfull Records, Error Records and Status, after which the list reloads.
 *
 * Rendered by <sub-header>, and shows itself only on the routes listed in IMPORT_EXCEL_ENTITIES, so a list
 * screen needs no code of its own.
 */
@Component({
    selector: 'import-excel-button',
    templateUrl: './import-excel-button.component.html',
    imports: [AppBsModalDirective, ButtonBusyDirective, LocalizePipe],
})
export class ImportExcelButtonComponent extends AppComponentBase {
    private _service = inject(BulkImportExportServiceProxy);
    private _route = inject(ActivatedRoute);
    private _router = inject(Router);

    /** The list's title; legacy captioned the popup "<popup caption> - <list caption>". */
    readonly caption = input<string>(undefined);

    readonly modal = viewChild<ModalDirective>('importExcelModal');

    readonly entity: string | undefined = IMPORT_EXCEL_ENTITIES[this._route.routeConfig?.path ?? ''];
    readonly visible = !!this.entity && this.isGranted('Pages.ImportExport.BulkImportExport.Import');

    readonly fileName = signal<string>('');
    readonly fileReady = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly downloading = signal<boolean>(false);
    readonly result = signal<ImportExcelOutput | undefined>(undefined);

    private fileBase64: string | undefined;

    show(): void {
        this.fileName.set('');
        this.fileReady.set(false);
        this.fileBase64 = undefined;
        this.result.set(undefined);
        this.modal().show();
    }

    onFileSelected(event: Event): void {
        const file = (event.target as HTMLInputElement).files?.[0];
        this.fileBase64 = undefined;
        this.fileReady.set(false);
        this.fileName.set(file?.name ?? '');
        if (!file) {
            return;
        }

        const reader = new FileReader();
        reader.onload = () => {
            // readAsDataURL yields "data:<mime>;base64,<payload>".
            const dataUrl = reader.result as string;
            this.fileBase64 = dataUrl.substring(dataUrl.indexOf(',') + 1);
            this.fileReady.set(true);
        };
        reader.readAsDataURL(file);
    }

    save(): void {
        if (!this.fileBase64) {
            // Legacy: "Please select a valid Excel file before importing."
            this.message.warn(this.l('ImportExcelSelectValidFile'));
            return;
        }

        const input = new ImportExcelInput();
        input.entityName = this.entity;
        input.fileName = this.fileName();
        input.fileBase64 = this.fileBase64;

        this.saving.set(true);
        this._service
            .importExcel(input)
            .pipe(finalize(() => this.saving.set(false)))
            .subscribe((output) => this.result.set(output));
    }

    downloadTemplate(): void {
        const input = new ImportExcelTemplateInput();
        input.entityName = this.entity;

        this.downloading.set(true);
        this._service
            .downloadImportExcelTemplate(input)
            .pipe(finalize(() => this.downloading.set(false)))
            .subscribe((output) => {
                const binary = atob(output.base64Content);
                const bytes = new Uint8Array(binary.length);
                for (let i = 0; i < binary.length; i++) {
                    bytes[i] = binary.charCodeAt(i);
                }

                const url = URL.createObjectURL(
                    new Blob([bytes], { type: 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet' })
                );
                const link = document.createElement('a');
                link.href = url;
                link.download = output.fileName;
                link.click();
                URL.revokeObjectURL(url);
            });
    }

    /** Legacy reloaded the list's collection source once the status popup was dismissed. */
    close(): void {
        const result = this.result();
        this.modal().hide();

        if (result && result.successfulRecords > result.skippedRecords) {
            const url = this._router.url;
            this._router
                .navigateByUrl(IMPORT_EXCEL_RELOAD_URL, { skipLocationChange: true })
                .then(() => this._router.navigateByUrl(url));
        }
    }
}
