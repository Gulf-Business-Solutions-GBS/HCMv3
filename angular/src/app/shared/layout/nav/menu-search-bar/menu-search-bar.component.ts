import { Component, HostListener, OnInit, inject, input, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import { AppNavigationService } from '../app-navigation.service';
import { ModuleNavigationService } from '../module-navigation.service';
import { ScreenNavigationService } from '../screen-navigation.service';
import { Router } from '@angular/router';

import { SearchableScreen, searchScreens } from './menu-search';
import { SCREEN_TYPE_LABELS, ScreenType, screenTypeOf } from './screen-type';
import { AutoComplete, AutoCompleteModule } from 'primeng/autocomplete';
import { FormsModule } from '@angular/forms';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { AppConsts } from '@shared/AppConsts';
import {
    GlobalSearchRecentItemDto,
    GlobalSearchRecentItemInput,
    GlobalSearchServiceProxy,
    SearchPeopleInput,
} from '@shared/service-proxies/service-proxies';

/** A screen of the menu, ready to be searched and opened. */
interface MenuScreen extends SearchableScreen {
    /** The path as localization keys, which is what a screen's type is worked out from. */
    pathKeys: string[];
    external?: boolean;
    parameters?: any;
}

/** One row in the dropdown. `kind` decides which template renders it and what selecting it does. */
interface GlobalSearchResult {
    kind: 'action' | 'person';
    /** Shown under "Recent", with a remove button. */
    recent?: boolean;
    name: string;
    /** Job title and email for a person, place in the menu for a screen. */
    subtitle?: string;
    /** Action only. */
    route?: string;
    /** Action only -- master, transaction, report and so on, shown as a coloured tag. */
    type?: ScreenType;
    typeLabel?: string;
    external?: boolean;
    parameters?: any;
    /** Person only -- the employee id the route is built from. */
    employeeId?: number;
    photoUrl?: string | null;
}

interface GlobalSearchGroup {
    label: string;
    items: GlobalSearchResult[];
    /** The "Recent" group, whose heading carries a "Clear recent" link. */
    recent?: boolean;
}

/**
 * The header's "search for actions or people" bar.
 *
 * Two sources in one field. ACTIONS are the menu the client already holds, so they are filtered locally
 * and appear instantly -- no round trip to learn that "business rules" is a screen. PEOPLE come from
 * GlobalSearchAppService, which any signed-in user of the tenant may call.
 *
 * The two are grouped rather than interleaved: a screen and a colleague are different kinds of answer,
 * and ranking them against each other would mean inventing a relevance score that satisfies neither.
 */
@Component({
    selector: 'menu-search-bar',
    templateUrl: './menu-search-bar.component.html',
    styleUrls: ['./menu-search-bar.component.css'],
    imports: [AutoCompleteModule, FormsModule, LocalizePipe],
})
export class MenuSearchBarComponent extends AppComponentBase implements OnInit {
    /** Matches the org-chart cards, so a face fetched for one is already cached for the other. */
    private static readonly PhotoSize = 112;

    /** Enough to be worth reading; more would bury the action results in a shared dropdown. */
    private static readonly PeopleLimit = 8;

    /** The same reasoning, for screens: the best matches come first, so the twentieth is already a poor one. */
    private static readonly ActionsLimit = 20;

    private _appNavigationService = inject(AppNavigationService);
    private _screenNavigation = inject(ScreenNavigationService);
    private _globalSearchService = inject(GlobalSearchServiceProxy);
    private router = inject(Router);

    /** Say where a screen is in the module menu. Set by the layouts that have one, like side-bar-menu's. */
    readonly byModule = input(false);

    private _moduleNavigation = inject(ModuleNavigationService);

    allMenuItems: MenuScreen[] = [];

    /**
     * A signal, not a plain field, because the app runs zoneless. People arrive over HTTP after the
     * keystroke that asked for them, and assigning a plain field from that callback schedules no change
     * detection -- the panel went on showing "No results found" until the next key press repainted it.
     */
    readonly searchResults = signal<GlobalSearchGroup[]>([]);

    isMenuSearchActive = false;

    /**
     * The field's own value: PrimeNG writes the chosen row here on select, and clearing it empties the
     * box. A signal for the same reason as searchResults -- an action clears it from inside
     * router.navigate().then(), long after the click Angular was watching, so a plain field left the
     * chosen screen's name sitting in the box after navigating away.
     */
    readonly selected = signal<string | GlobalSearchResult>('');

    /** Off while the empty field shows the recent list, so a user with no history sees nothing, not "No results found". */
    readonly showEmptyMessage = signal(true);

    /**
     * Fires as soon as a result is chosen, so a host that opened this in an overlay -- the mobile header
     * does -- can close itself. Emitted before navigation rather than after, because the overlay should
     * come down on the tap, not once the target route has finished resolving.
     */
    readonly resultSelected = output<void>();

    ngOnInit(): void {
        this.initializeMenuSearch();
    }

    private readonly _autoComplete = viewChild(AutoComplete);

    /** Ctrl+K (Cmd+K) from anywhere puts the cursor in the search, so the menu is never needed. */
    @HostListener('document:keydown', ['$event'])
    focusOnShortcut(event: KeyboardEvent): void {
        if ((event.ctrlKey || event.metaKey) && !event.altKey && !event.shiftKey && event.key?.toLowerCase() === 'k') {
            const input = this._autoComplete()?.inputEL?.nativeElement as HTMLInputElement | undefined;
            if (input?.offsetParent) {
                event.preventDefault();
                input.focus();
                input.select();
            }
        }
    }

    /** Identifies the latest search, so answers to superseded keystrokes can be dropped. */
    private _searchId = 0;

    /**
     * Actions are resolved synchronously and shown at once; people arrive when the server answers and are
     * merged in. Doing it this way means the dropdown never waits on the network to show a screen match,
     * which is the common case and the one that has to feel instant.
     */
    search(event: { query: string }): void {
        const query = (event.query || '').trim();

        // An empty box -- the field was just focused -- shows what this user opened last instead.
        if (!query) {
            this.showEmptyMessage.set(false);
            this._searchId++;
            this.showRecent();
            return;
        }

        this.showEmptyMessage.set(true);

        const actions = this.searchActions(query);
        const searchId = ++this._searchId;

        // PrimeNG decides whether to open the dropdown on the FIRST suggestions it gets after a search and
        // ignores later ones for that purpose. Publishing an empty action list here -- "1002" matches no
        // screen -- made it settle on "nothing", and the people that arrived a moment later never showed
        // until another keystroke searched again. So an empty action list waits for the people.
        if (actions.length) {
            this.searchResults.set(this.buildGroups(actions, []));
        }

        this._globalSearchService.searchPeople(this.buildPeopleInput(query)).subscribe({
            next: (result) => {
                // A slower answer to an earlier keystroke must not replace the results for what is typed now.
                if (searchId !== this._searchId) {
                    return;
                }

                const people = (result.people ?? []).map((person) => this.toPersonResult(person));
                this.searchResults.set(this.buildGroups(actions, people));
            },
            // A failed people lookup must not blank the action results that already rendered.
            error: () => {
                if (searchId === this._searchId) {
                    this.searchResults.set(this.buildGroups(actions, []));
                }
            },
        });
    }

    selectResult(event: any): void {
        const item: GlobalSearchResult = event?.value;

        if (!item) {
            return;
        }

        this.resultSelected.emit();

        if (item.kind === 'person') {
            this.selected.set('');
            this.remember(item);
            this.navigate(`/app/admin/employees/${item.employeeId}`, undefined, false);
            return;
        }

        if (!item.route) {
            return;
        }

        this.remember(item);
        this.navigate(item.route, item.parameters, item.external);
    }

    /**
     * The ✕ on a recent row. Stops the click reaching the row, which would otherwise open the result it is
     * removing.
     */
    removeRecent(event: Event, item: GlobalSearchResult): void {
        event.preventDefault();
        event.stopPropagation();

        this._globalSearchService.removeRecentSearch(this.toRecentInput(item)).subscribe(() => this.showRecent());
    }

    clearRecent(event: Event): void {
        event.preventDefault();
        event.stopPropagation();

        this._globalSearchService.clearRecentSearches().subscribe(() => this.setRecent([]));
    }

    /**
     * The user's last opened results, from the server each time the empty field is focused -- so a list
     * changed in another tab or on another machine is current. A screen the user can no longer open is
     * left out: only routes in the menu built from their permissions are shown.
     */
    private showRecent(): void {
        this._globalSearchService.getRecentSearches().subscribe({
            next: (result) => {
                const items = (result.items ?? [])
                    .map((entry) => this.toRecentResult(entry))
                    .filter((entry): entry is GlobalSearchResult => !!entry);

                this.setRecent(items);
            },
            // The recent list is a convenience; failing to load it must not show an error in the header.
            error: () => this.setRecent([]),
        });
    }

    /**
     * Shows the recent list, or closes the dropdown when there is nothing left in it. Clearing the list, or
     * removing its last entry, otherwise left an empty white panel open under the field: PrimeNG only
     * decides to hide the dropdown right after a search, not when the list empties later.
     */
    private setRecent(items: GlobalSearchResult[]): void {
        if (items.length) {
            this.searchResults.set([{ label: this.l('RecentSearches'), items, recent: true }]);
            return;
        }

        this.searchResults.set([]);
        this._autoComplete()?.hide();
    }

    private toRecentResult(entry: GlobalSearchRecentItemDto): GlobalSearchResult | null {
        if (entry.kind === 'person' && entry.person) {
            return { ...this.toPersonResult(entry.person), recent: true };
        }

        const menuItem = this.allMenuItems?.find((item) => item.route === entry.route);
        if (!menuItem) {
            return null;
        }

        return {
            ...this.toActionResult({ ...menuItem, code: this._screenNavigation.codeForRoute(menuItem.route) }),
            recent: true,
        };
    }

    /** Saved in the background; the user is already on their way, so a failure is not worth telling them about. */
    private remember(item: GlobalSearchResult): void {
        this._globalSearchService.addRecentSearch(this.toRecentInput(item)).subscribe({ error: () => undefined });
    }

    private toRecentInput(item: GlobalSearchResult): GlobalSearchRecentItemInput {
        const input = new GlobalSearchRecentItemInput();
        input.kind = item.kind;
        if (item.kind === 'person') {
            input.employeeId = item.employeeId;
        } else {
            input.route = item.route;
        }
        return input;
    }

    /**
     * Falls back to the blank avatar when the photo endpoint 404s, which it does for anyone without one.
     *
     * Replaces the row through the signal rather than mutating it in place: zoneless again -- an image
     * error fires outside any handler Angular is watching, so a mutated field would leave the broken
     * image on screen until something else happened to repaint.
     */
    onPhotoError(result: GlobalSearchResult): void {
        this.searchResults.update((groups) =>
            groups.map((group) => ({
                ...group,
                items: group.items.map((item) => (item === result ? { ...item, photoUrl: null } : item)),
            }))
        );
    }

    /**
     * Matches on name, Screen Code, legacy wording and place in the menu, in the SAME box -- no second search
     * field. See menu-search.ts for the order. Somebody who knows a screen is SPY007 should be able to type it
     * where they already type its name, and somebody who does not should never notice codes exist here.
     */
    private searchActions(query: string): GlobalSearchResult[] {
        const screens = this.allMenuItems.map((item) => ({ ...item, code: this._screenNavigation.codeForRoute(item.route) }));

        return searchScreens(screens, query, MenuSearchBarComponent.ActionsLimit).map((screen) => this.toActionResult(screen));
    }

    private toActionResult(screen: MenuScreen & { code?: string }): GlobalSearchResult {
        return {
            kind: 'action',
            // The code rides in the label so a result is identifiable at a glance and the person
            // learns the code of a screen they reached by name.
            name: this.labelFor(screen.name, screen.code),
            // Where it sits: several screens share a name, and it teaches the menu to anyone who wants it.
            subtitle: screen.path.join(' › ') || undefined,
            route: screen.route,
            external: screen.external,
            parameters: screen.parameters,
            ...this.typeOf(screen),
        };
    }

    /** Derived here, from what the menu and the screen catalogue already say: the server holds no type for a screen. */
    private typeOf(screen: MenuScreen): { type: ScreenType; typeLabel: string } {
        const type = screenTypeOf({
            route: screen.route,
            key: screen.key,
            pathKeys: screen.pathKeys,
            module: this._screenNavigation.screenForRoute(screen.route)?.module,
        });

        return { type, typeLabel: this.l(SCREEN_TYPE_LABELS[type]) };
    }

    private buildPeopleInput(query: string): SearchPeopleInput {
        const input = new SearchPeopleInput();
        input.filter = query;
        input.maxResultCount = MenuSearchBarComponent.PeopleLimit;
        return input;
    }

    private toPersonResult(person: any): GlobalSearchResult {
        const name = this.isRtl ? person.fullNameAr || person.fullNameEn : person.fullNameEn;
        const jobTitle = this.isRtl ? person.jobTitleAr || person.jobTitleEn : person.jobTitleEn;
        const title = [person.code, name].filter((part) => !!part).join(' - ');

        return {
            kind: 'person',
            // "E0012 - Ahmed Ali", then job title and work email beneath it.
            name: title,
            // Both when known, whichever exists otherwise, and nothing at all rather than a stray dash.
            subtitle: [jobTitle, person.email].filter((part) => !!part).join(' — ') || undefined,
            employeeId: person.id,
            photoUrl: person.hasPhoto
                ? `${AppConsts.remoteServiceBaseUrl}/api/employee-photo/${person.id}?size=${MenuSearchBarComponent.PhotoSize}`
                : null,
        };
    }

    /** Empty groups are dropped so the dropdown never shows a heading with nothing under it. */
    private buildGroups(actions: GlobalSearchResult[], people: GlobalSearchResult[]): GlobalSearchGroup[] {
        const groups: GlobalSearchGroup[] = [];

        if (actions.length) {
            groups.push({ label: this.l('Actions'), items: actions });
        }

        if (people.length) {
            groups.push({ label: this.l('People'), items: people });
        }

        return groups;
    }

    private get isRtl(): boolean {
        return abp.localization.currentLanguage.name?.startsWith('ar') ?? false;
    }

    private navigate(route: string, parameters: any, external: boolean): void {
        // item.external, NOT event.external. The event is PrimeNG's { originalEvent, value } wrapper and
        // has no such property, so this branch never fired and an external link was handed to the
        // router as an internal path -- where it matched nothing and silently did nothing.
        if (external) {
            window.open(route, '_blank');
            this.selected.set('');
            return;
        }

        this.router
            .navigate([route], { queryParams: parameters })
            .then((navigated) => {
                this.selected.set('');

                // Also FALSE when the target is the screen already open: the router skips a same-URL
                // navigation and reports it as not navigated. That is not a refusal, so say nothing.
                const alreadyThere = this.router.isActive(
                    this.router.createUrlTree([route], { queryParams: parameters }),
                    { paths: 'exact', queryParams: 'subset', fragment: 'ignored', matrixParams: 'ignored' }
                );

                if (!navigated && !alreadyThere) {
                    // navigate() resolves FALSE when a guard blocks -- it does not reject. AppRouteGuard
                    // redirects a denied user to the "best route", which is usually the dashboard, so
                    // somebody already on the dashboard sees the overlay close and nothing else happen.
                    // Saying so turns an invisible refusal into an explanation.
                    this.message.warn(this.l('ScreenNotPermittedOrUnavailable'));
                }
            })
            .catch((error) => {
                // A genuine routing failure -- an unmatched path, or a chunk that would not load.
                console.error('Navigation error:', error);
                this.selected.set('');
                this.message.warn(this.l('ScreenNotPermittedOrUnavailable'));
            });
    }

    private labelFor(name: string, code: string | undefined): string {
        return code && this._screenNavigation.showScreenCodes() ? name + ' (' + code + ')' : name;
    }

    private getAllMenuItems(): MenuScreen[] {
        const screens = this.byModule()
            ? this._moduleNavigation.screens()
            : this._appNavigationService.getVisibleScreens();

        return screens.map(({ item, path }) => ({
            name: this.l(item.name),
            key: item.name,
            route: item.route,
            path: path.map((group) => this.l(group)),
            pathKeys: path,
            external: item.external,
            parameters: item.parameters,
        }));
    }

    private initializeMenuSearch() {
        this.isMenuSearchActive = false;
        let themeSettings = this.currentTheme.baseSettings;

        if (themeSettings && themeSettings.menu && themeSettings.menu.searchActive) {
            this.allMenuItems = this.getAllMenuItems();
            this.isMenuSearchActive = true;
        }
    }
}
