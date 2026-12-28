import { Component, ElementRef, HostListener, inject, output, signal } from '@angular/core';
import { NgClass } from '@angular/common';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { AppModule, ModuleNavigationService } from '../module-navigation.service';
import { MenuLineIconPipe } from '../menu-line-icon.pipe';

/**
 * The burger button in the header and the list of modules it opens. Names only, by request.
 *
 * It is the one place a module is chosen, at every width. Below lg the left menu is a drawer that is closed
 * until asked for, so choosing a module there fills the drawer and the layout opens it (see `chosen`); the page
 * stays, because the drawer covers it and the next tap is on a sub-menu.
 */
@Component({
    selector: 'module-menu-burger',
    templateUrl: './module-menu-burger.component.html',
    styleUrl: './module-menu.component.css',
    imports: [MenuLineIconPipe, LocalizePipe, NgClass],
})
export class ModuleMenuBurgerComponent {
    readonly moduleNavigation = inject(ModuleNavigationService);
    readonly isOpen = signal(false);

    /** A module was chosen; the layout opens the drawer on a phone. */
    readonly chosen = output<void>();

    private readonly _phone = window.matchMedia('(max-width: 991.98px)');

    private _element = inject<ElementRef<HTMLElement>>(ElementRef);

    toggle(): void {
        this.isOpen.update((open) => !open);
    }

    select(module: AppModule): void {
        this.isOpen.set(false);

        if (this._phone.matches) {
            this.moduleNavigation.show(module);
        } else {
            this.moduleNavigation.select(module);
        }

        this.chosen.emit();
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
