import { Component, DestroyRef, ElementRef, HostListener, computed, inject, signal } from '@angular/core';
import { NgClass } from '@angular/common';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { AppModule, ModuleNavigationService } from '../module-navigation.service';
import { MenuLineIconPipe } from '../menu-line-icon.pipe';

/**
 * Modules as tabs across the top. There is room for ten: when there are more modules than that, the tenth tab
 * is a dropdown with the rest, so the bar never grows however many modules are added.
 */
@Component({
    selector: 'module-menu-top',
    templateUrl: './module-menu-top.component.html',
    styleUrl: './module-menu.component.css',
    imports: [MenuLineIconPipe, LocalizePipe, NgClass],
})
export class ModuleMenuTopComponent {
    static readonly MaxTabs = 10;
    static readonly MinTabs = 4;

    /** Narrowest a tab can be and still show a two-word module name on two lines. */
    private static readonly TabWidth = 100;

    readonly moduleNavigation = inject(ModuleNavigationService);
    readonly isMoreOpen = signal(false);

    /** How many tabs fit, the dropdown included. Ten unless the window is too narrow for ten. */
    readonly tabCount = signal(ModuleMenuTopComponent.MaxTabs);

    private _element = inject<ElementRef<HTMLElement>>(ElementRef);

    readonly tabs = computed<AppModule[]>(() => {
        const modules = this.moduleNavigation.modules();
        return modules.length <= this.tabCount() ? modules : modules.slice(0, this.tabCount() - 1);
    });

    readonly moreModules = computed<AppModule[]>(() => this.moduleNavigation.modules().slice(this.tabs().length));

    /** The open module when it lives in the dropdown: the last tab then carries its name instead of "More". */
    readonly activeMoreModule = computed<AppModule | undefined>(() =>
        this.moreModules().find((module) => module.name === this.moduleNavigation.activeModule()?.name)
    );

    constructor() {
        const observer = new ResizeObserver(() => this.fitTo(this._element.nativeElement.clientWidth));
        observer.observe(this._element.nativeElement);
        inject(DestroyRef).onDestroy(() => observer.disconnect());
    }

    fitTo(width: number): void {
        // Zero while the bar is hidden on a phone; keep the last answer rather than fit to nothing.
        if (width > 0) {
            const fitting = Math.floor(width / ModuleMenuTopComponent.TabWidth);
            this.tabCount.set(
                Math.min(ModuleMenuTopComponent.MaxTabs, Math.max(ModuleMenuTopComponent.MinTabs, fitting))
            );
        }
    }

    toggleMore(): void {
        this.isMoreOpen.update((open) => !open);
    }

    select(module: AppModule): void {
        this.isMoreOpen.set(false);
        this.moduleNavigation.select(module);
    }

    @HostListener('document:click', ['$event'])
    closeOnOutsideClick(event: Event): void {
        if (this.isMoreOpen() && !this._element.nativeElement.contains(event.target as Node)) {
            this.isMoreOpen.set(false);
        }
    }

    @HostListener('document:keydown.escape')
    closeMore(): void {
        this.isMoreOpen.set(false);
    }
}
