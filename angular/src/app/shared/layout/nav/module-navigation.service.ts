import { Injectable, computed, inject, signal } from '@angular/core';
import { NavigationEnd, Router } from '@angular/router';
import { filter } from 'rxjs/operators';
import { FormattedStringValueExtracter } from '@shared/helpers/FormattedStringValueExtracter';
import { AppMenuItem } from './app-menu-item';
import { AppNavigationService } from './app-navigation.service';

/** One entry of the burger menu or the top menu, with the left menu that belongs to it. */
export interface AppModule {
    /** Localization key, and the module's identity. */
    name: string;
    icon: string;
    items: AppMenuItem[];
}

/**
 * Splits the application menu into modules: pick one in the burger menu or the top menu, and the left menu
 * shows that module's own screens.
 *
 * A MODULE IS A TOP-LEVEL GROUP OF AppNavigationService, NOTHING ELSE. Those groups follow the source folders
 * (PayrollManagement, TimeManagement, ...), here and in legacy HRMS, so a screen's module is always the folder its
 * code lives in. Nothing is regrouped here, and a group added to the menu becomes a module by itself.
 *
 * The exception is the handful of top-level entries that are single screens rather than groups. A module with
 * one screen in it would waste a tab, so they are listed under Home, or under the module named in
 * standaloneScreenModules.
 */
@Injectable({ providedIn: 'root' })
export class ModuleNavigationService {
    static readonly HomeModule = 'Home';

    /** The modules used every day, first. They get the tabs of the top menu; the rest keep the menu's order. */
    private static readonly leadingModules = [
        ModuleNavigationService.HomeModule,
        'EmployeeSelfService',
        'PersonnelAdministration',
        'OrganizationManagement',
        'TimeManagement',
        'PayrollManagement',
        'Recruitment',
        'PerformanceManagement',
        'AnalysisReports',
    ];

    private static readonly standaloneScreenModules: Record<string, string> = {
        PrintReports: 'AnalysisReports',
        ReportDistribution: 'AnalysisReports',
        ConfigureBusinessRules: 'SystemSettings',
    };

    private _appNavigationService = inject(AppNavigationService);
    private _router = inject(Router);

    private readonly _allModules = signal<AppModule[]>([]);
    private readonly _activeName = signal<string | null>(null);

    /** Only the modules this user can open something in. */
    readonly modules = computed<AppModule[]>(() =>
        this._allModules()
            .map((module) => ({
                ...module,
                items: module.items.filter((item) => this._appNavigationService.showMenuItem(item)),
            }))
            .filter((module) => module.items.length > 0)
    );

    readonly activeModule = computed<AppModule | undefined>(
        () => this.modules().find((module) => module.name === this._activeName()) ?? this.modules()[0]
    );

    constructor() {
        this._allModules.set(this.buildModules(this._appNavigationService.getMenu().items));
        this.followRoute(this._router.url);

        this._router.events
            .pipe(filter((event): event is NavigationEnd => event instanceof NavigationEnd))
            .subscribe((event) => this.followRoute(event.urlAfterRedirects));
    }

    /**
     * Opens a module's left menu. The page behind it stays where it is, except when there is nothing to choose
     * from: Home is a page in its own right, and a module with a single screen is that screen.
     */
    select(module: AppModule): void {
        this._activeName.set(module.name);

        const onlyItem = module.items.length === 1 && !module.items[0].items.length ? module.items[0] : undefined;
        const target = module.name === ModuleNavigationService.HomeModule ? module.items[0] : onlyItem;

        if (target?.route && !target.external) {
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

    private buildModules(menuItems: AppMenuItem[]): AppModule[] {
        const home: AppModule = { name: ModuleNavigationService.HomeModule, icon: 'flaticon-home', items: [] };
        const groups = menuItems
            .filter((item) => item.items.length)
            .map((item) => ({ name: item.name, icon: item.icon, items: [...item.items] }));

        for (const screen of menuItems.filter((item) => !item.items.length)) {
            const owner = ModuleNavigationService.standaloneScreenModules[screen.name];
            (groups.find((group) => group.name === owner) ?? home).items.push(screen);
        }

        const rank = (module: AppModule) => {
            const index = ModuleNavigationService.leadingModules.indexOf(module.name);
            return index < 0 ? ModuleNavigationService.leadingModules.length : index;
        };

        // Array.sort is stable, so everything outside leadingModules stays in menu order.
        return [home, ...groups].sort((a, b) => rank(a) - rank(b));
    }
}
