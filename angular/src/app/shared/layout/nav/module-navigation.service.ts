import { Injectable, computed, inject, signal } from '@angular/core';
import { NavigationEnd, Router } from '@angular/router';
import { filter } from 'rxjs/operators';
import { FormattedStringValueExtracter } from '@shared/helpers/FormattedStringValueExtracter';
import { AppMenuItem } from './app-menu-item';
import { AppNavigationService } from './app-navigation.service';
import { MENU_LAYOUT } from './menu-layout';

/** One entry of the burger menu or the top menu, with the left menu that belongs to it. */
export interface AppModule {
    /** Localization key, and the module's identity. */
    name: string;
    icon: string;
    items: AppMenuItem[];
}

/** A screen this user can open, with where it stands: module, then sub-menu if it is in one. */
export interface PlacedScreen {
    item: AppMenuItem;
    path: string[];
}

/**
 * Arranges the application menu into modules: pick one in the burger menu or the top menu, and the left menu
 * shows that module's own screens. The arrangement itself is in menu-layout.ts.
 *
 * Employee Self Service is not in the layout: it is its own application with its own menu, so it follows the
 * other modules exactly as AppNavigationService defines it.
 */
@Injectable({ providedIn: 'root' })
export class ModuleNavigationService {
    static readonly HomeModule = 'Home';

    static readonly SelfServiceModule = 'EmployeeSelfService';

    private static readonly OverviewPath = '/app/main/module/';

    private _appNavigationService = inject(AppNavigationService);
    private _router = inject(Router);

    private readonly _activeName = signal<string | null>(null);

    /** Only the modules this user can open something in, holding only the screens they can open. */
    readonly modules = computed<AppModule[]>(() => this.buildModules());

    /** The same screens as a flat list, each once, for the global search. */
    readonly screens = computed<PlacedScreen[]>(() => {
        const placed = new Map<string, PlacedScreen>();

        for (const screen of this.modules().flatMap((module) => this.screensOf(module))) {
            if (!placed.has(screen.item.route)) {
                placed.set(screen.item.route, screen);
            }
        }

        return [...placed.values()];
    });

    readonly activeModule = computed<AppModule | undefined>(
        () => this.modules().find((module) => module.name === this._activeName()) ?? this.modules()[0]
    );

    constructor() {
        this.followRoute(this._router.url);

        this._router.events
            .pipe(filter((event): event is NavigationEnd => event instanceof NavigationEnd))
            .subscribe((event) => this.followRoute(event.urlAfterRedirects));
    }

    /** Every screen of a module the user can open, sub-menu by sub-menu. */
    screensOf(module: AppModule): PlacedScreen[] {
        const collect = (items: AppMenuItem[], path: string[]): PlacedScreen[] =>
            items
                .filter((item) => this._appNavigationService.showMenuItem(item))
                .flatMap((item) => [...(item.route ? [{ item, path }] : []), ...collect(item.items, [...path, item.name])]);

        return collect(module.items, [module.name]);
    }

    /** The module's first page, or undefined when it needs none: Home is a page, and so is a single screen. */
    overviewRoute(module: AppModule): string | undefined {
        const isSingleScreen = module.items.length === 1 && !module.items[0].items.length;

        return module.name === ModuleNavigationService.HomeModule || isSingleScreen
            ? undefined
            : ModuleNavigationService.OverviewPath + module.name;
    }

    /** True for a module's overview page: the page a module opens on, not one somebody chose from its menu. */
    isOverview(url: string): boolean {
        return url.startsWith(ModuleNavigationService.OverviewPath);
    }

    /** Fills the left menu with a module and leaves the page alone: on a phone the menu covers the page anyway. */
    show(module: AppModule): void {
        this._activeName.set(module.name);
    }

    /** Opens a module: its left menu, and its overview beside it. */
    select(module: AppModule): void {
        this._activeName.set(module.name);

        const overview = this.overviewRoute(module);
        if (overview) {
            this._router.navigate([overview]);
            return;
        }

        const target = module.items[0];
        if (target.route && !target.external) {
            this._router.navigate([target.route], { queryParams: target.parameters });
        }
    }

    /**
     * Keeps the module in step with the page, however the page was reached -- search, a favourite, a bookmark.
     * A page that is in no menu (or is also in the module already open) leaves the module as it is.
     */
    private followRoute(url: string): void {
        const path = this.cleanPath(url);
        const modules = this.modules();

        if (path.startsWith(ModuleNavigationService.OverviewPath)) {
            this._activeName.set(path.slice(ModuleNavigationService.OverviewPath.length));
            return;
        }

        const scored = modules.map((module) => ({ name: module.name, score: this.matchScore(module.items, path) }));
        const best = Math.max(0, ...scored.map((entry) => entry.score));

        if (!best) {
            return;
        }

        const candidates = scored.filter((entry) => entry.score === best);
        if (!candidates.some((entry) => entry.name === this._activeName())) {
            this._activeName.set(candidates[0].name);
        }
    }

    /**
     * How well the path belongs to these items: 0 not at all, and otherwise the longer the matching route the
     * better, so a record page (/employees/12) belongs to its list (/employees). An exact match beats both.
     */
    private matchScore(items: AppMenuItem[], path: string): number {
        let best = 0;

        for (const item of items) {
            if (item.items.length) {
                best = Math.max(best, this.matchScore(item.items, path));
                continue;
            }

            if (!item.route || item.external) {
                continue;
            }

            const route = this.cleanPath(item.route);
            if (path === route || this.matchesTemplate(item, path)) {
                return Number.MAX_SAFE_INTEGER;
            }

            if (path.startsWith(route + '/')) {
                best = Math.max(best, route.length);
            }
        }

        return best;
    }

    private matchesTemplate(item: AppMenuItem, path: string): boolean {
        return (item.routeTemplates ?? []).some(
            (template) => new FormattedStringValueExtracter().Extract(path, template).IsMatch
        );
    }

    private cleanPath(url: string): string {
        return (url || '').split(/[?#]/)[0].replace(/\/$/, '');
    }

    /**
     * Starts from the screens the user may open, so moving a screen in the layout can never show it to somebody
     * its place in AppNavigationService hides it from.
     */
    private buildModules(): AppModule[] {
        const visible = this._appNavigationService
            .getVisibleScreens()
            .filter((screen) => screen.path[0] !== ModuleNavigationService.SelfServiceModule);
        const selfService = this._appNavigationService
            .getMenu()
            .items.find((item) => item.name === ModuleNavigationService.SelfServiceModule);
        const selfServiceItems =
            selfService && this._appNavigationService.showMenuItem(selfService)
                ? selfService.items.filter((item) => this._appNavigationService.showMenuItem(item))
                : [];

        const byRoute = new Map(visible.map((screen) => [screen.item.route, screen.item]));
        // A self-service screen the layout places as well, such as Approvals under My Tasks, is in both.
        selfServiceItems
            .filter((item) => item.route && !byRoute.has(item.route))
            .forEach((item) => byRoute.set(item.route, item));

        const unplaced = this.findUnplaced(visible);

        const modules = MENU_LAYOUT.map((module) => ({
            name: module.name,
            icon: module.icon,
            items: module.groups.flatMap((group) => {
                const items = group.screens
                    .flatMap((route) => [byRoute.get(route), ...(unplaced.get(route) ?? [])])
                    .filter((item): item is AppMenuItem => !!item);

                return group.name && items.length
                    ? [new AppMenuItem(group.name, '', 'flaticon-folder-1', '', [], items)]
                    : items;
            }),
        }));

        if (selfService) {
            modules.push({ name: selfService.name, icon: selfService.icon, items: selfServiceItems });
        }

        return modules.filter((module) => module.items.length);
    }

    /**
     * Screens somebody added to the menu but not to the layout, by the route each should follow: its neighbour
     * in the menu. A unit test catches them, so this only keeps a screen from vanishing until it is placed.
     */
    private findUnplaced(visible: PlacedScreen[]): Map<string, AppMenuItem[]> {
        const placed = new Set(MENU_LAYOUT.flatMap((module) => module.groups.flatMap((group) => group.screens)));
        const unplaced = new Map<string, AppMenuItem[]>();
        let neighbour = MENU_LAYOUT[0].groups[0].screens[0];

        for (const { item } of visible) {
            if (placed.has(item.route)) {
                neighbour = item.route;
            } else {
                unplaced.set(neighbour, [...(unplaced.get(neighbour) ?? []), item]);
            }
        }

        return unplaced;
    }
}
