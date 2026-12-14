import { Component, computed, inject, output, signal, viewChild } from '@angular/core';
import { TableModule } from 'primeng/table';
import { ModalDirective } from 'ngx-bootstrap/modal';
import { finalize } from 'rxjs/operators';

import { AppComponentBase } from '@shared/common/app-component-base';
import { AppBsModalDirective } from '@shared/common/appBsModal/app-bs-modal.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { BusyIfDirective } from '@shared/utils/busy-if.directive';
import { FileDownloadService } from '@shared/utils/file-download.service';
import {
    BankFileMissingNetPayDto,
    BankFileNetPayWarningDto,
    BankFileRegisterFilter,
    BankFilesServiceProxy,
    ExportBankFileMissingNetPayInput,
    GenerateBankFileInput,
} from '@shared/service-proxies/service-proxies';

/**
 * Port of legacy uscBankFile's "Net Pay Not Calculated" popup (uscBankFile.ascx popupNetPayWarning): the salary
 * registers that stopped the bank file, with the All / Main / Retro filters and their counts, Export, and -- only when
 * the payroll setting allows it -- Force Generate Bank File.
 */
@Component({
    selector: 'bankFileNetPayModal',
    templateUrl: './bank-file-net-pay-modal.component.html',
    imports: [AppBsModalDirective, TableModule, LocalizePipe, BusyIfDirective],
})
export class BankFileNetPayModalComponent extends AppComponentBase {
    private _bankFileService = inject(BankFilesServiceProxy);
    private _fileDownloadService = inject(FileDownloadService);

    /** The run to repeat, with the server's token for the list the user agreed to. */
    readonly force = output<GenerateBankFileInput>();

    readonly modal = viewChild<ModalDirective>('netPayModal');

    readonly BankFileRegisterFilter = BankFileRegisterFilter;

    readonly active = signal<boolean>(false);
    readonly working = signal<boolean>(false);
    readonly warning = signal<BankFileNetPayWarningDto | undefined>(undefined);
    readonly registerFilter = signal<BankFileRegisterFilter>(BankFileRegisterFilter.All);

    /** Exactly what was sent when the warning came back: the screen's filters may be changed behind the popup. */
    private _input?: GenerateBankFileInput;

    readonly registers = computed<BankFileMissingNetPayDto[]>(() => this.warning()?.registers ?? []);
    readonly mainCount = computed(() => this.registers().filter((r) => !r.isRetro).length);
    readonly retroCount = computed(() => this.registers().filter((r) => r.isRetro).length);

    readonly shown = computed<BankFileMissingNetPayDto[]>(() => {
        switch (this.registerFilter()) {
            case BankFileRegisterFilter.Main:
                return this.registers().filter((r) => !r.isRetro);
            case BankFileRegisterFilter.Retro:
                return this.registers().filter((r) => r.isRetro);
            default:
                return this.registers();
        }
    });

    show(warning: BankFileNetPayWarningDto, input: GenerateBankFileInput): void {
        this._input = input;
        this.warning.set(warning);
        this.registerFilter.set(BankFileRegisterFilter.All);
        this.active.set(true);
        this.modal().show();
    }

    close(): void {
        this.active.set(false);
        this.modal().hide();
    }

    /** Legacy btnExportNetPayWarning_Click: the rows the filter shows. */
    exportRegisters(): void {
        const input = Object.assign(new ExportBankFileMissingNetPayInput(), this._input, {
            registerFilter: this.registerFilter(),
        });

        this.working.set(true);
        this._bankFileService
            .exportMissingNetPay(input)
            .pipe(finalize(() => this.working.set(false)))
            .subscribe((file) => this._fileDownloadService.downloadTempFile(file));
    }

    forceGenerate(): void {
        this.message.confirm(
            this.l('BankFileForceGenerateConfirm'),
            this.l('BankFileForceGenerate'),
            (isConfirmed) => {
                if (!isConfirmed) {
                    return;
                }

                const input = Object.assign(new GenerateBankFileInput(), this._input, {
                    forceWithoutNetPay: true,
                    netPayWarningToken: this.warning()?.token,
                });

                this.close();
                this.force.emit(input);
            }
        );
    }
}
