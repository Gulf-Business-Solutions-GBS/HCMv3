import { Component, ElementRef, HostListener, inject, signal } from '@angular/core';
import { NgClass } from '@angular/common';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { AppModule, ModuleNavigationService } from '../module-navigation.service';

/** The burger button in the header and the list of modules it opens. Names only, by request. */
@Component({
    selector: 'module-menu-burger',
    templateUrl: './module-menu-burger.component.html',
    styleUrl: './module-menu.component.css',
    imports: [LocalizePipe, NgClass],
})
export class ModuleMenuBurgerComponent {
    readonly moduleNavigation = inject(ModuleNavigationService);
    readonly isOpen = signal(false);

    private _element = inject<ElementRef<HTMLElement>>(ElementRef);

    toggle(): void {
        this.isOpen.update((open) => !open);
    }

    select(module: AppModule): void {
        this.isOpen.set(false);
        this.moduleNavigation.select(module);
    }

    @HostListener('document:click', ['$event'])
    closeOnOutsideClick(event: Event): void {
        if (this.isOpen() && !this._element.nativeElement.contains(event.target as Node)) {
            this.isOpen.set(false);
        }
    }

    @HostListener('document:keydown.escape')
    close(): void {
        this.isOpen.set(false);
    }
}
