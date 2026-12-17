import { Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { AppComponentBase } from '@shared/common/app-component-base';
import { appModuleAnimation } from '@shared/animations/routerTransition';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { SubHeaderComponent } from '@app/shared/common/sub-header/sub-header.component';
import { ModuleNavigationService, PlacedScreen } from '@app/shared/layout/nav/module-navigation.service';

interface OverviewCard {
    name: string;
    screens: PlacedScreen[];
}

/** The first page of a module: its sub-menus as cards, with a link to every screen the user may open. */
@Component({
    templateUrl: './module-overview.component.html',
    styleUrl: './module-overview.component.css',
    animations: [appModuleAnimation()],
    imports: [RouterLink, LocalizePipe, SubHeaderComponent],
})
export class ModuleOverviewComponent extends AppComponentBase {
    /** A sub-menu of reports has 37 screens; beyond this many the rest wait behind a button. */
    static readonly ScreensPerCard = 8;

    private _moduleNavigation = inject(ModuleNavigationService);
    private readonly _params = toSignal(inject(ActivatedRoute).paramMap);

    readonly expanded = signal<string[]>([]);

    readonly module = computed(() =>
        this._moduleNavigation.modules().find((module) => module.name === this._params()?.get('name'))
    );

    readonly cards = computed<OverviewCard[]>(() => {
        const module = this.module();
        const cards = new Map<string, PlacedScreen[]>();

        for (const screen of module ? this._moduleNavigation.screensOf(module) : []) {
            // Second step of the path: the sub-menu, or the module itself for a screen directly under it.
            const name = screen.path[1] ?? module.name;
            cards.set(name, [...(cards.get(name) ?? []), screen]);
        }

        return [...cards].map(([name, screens]) => ({ name, screens }));
    });

    shown(card: OverviewCard): PlacedScreen[] {
        return this.expanded().includes(card.name) ? card.screens : card.screens.slice(0, ModuleOverviewComponent.ScreensPerCard);
    }

    expand(card: OverviewCard): void {
        this.expanded.update((names) => [...names, card.name]);
    }
}
