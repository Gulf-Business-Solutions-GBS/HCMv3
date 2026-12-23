import { Injectable, OnDestroy, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { PermissionCheckerService } from 'abp-ng2-module';
import {
    EntitySchemaDto,
    HelpMetadataServiceProxy,
    PropertySchemaDto,
} from '@shared/service-proxies/service-proxies';
import { AppConsts } from '@shared/AppConsts';

/** Must match AppPermissions.Pages_Administration_HelpTechnicalInfo. */
const TECHNICAL_INFO_PERMISSION = 'Pages.Administration.HelpTechnicalInfo';

/** One documented field. Shape is produced by tools/help/help-tool.mjs build. */
export interface HelpField {
    id: string;
    label: string;
    section: string;
    aliases: string[];
    rules: string | null;
    /**
     * Where the value is stored, when that is not the page's own entity. Absent: the page's entity, in the
     * property the id names. null: nowhere -- it is worked out on the screen or only steers the save.
     */
    column?: { entity: string; property: string } | null;
    when: string | null;
    html: string;
    adminHtml: string;
    stub: boolean;
}

export interface HelpPageContent {
    helpId: string;
    lang: string;
    title: string;
    entity: string;
    overviewHtml: string;
    aliasIndex: Record<string, string>;
    fields: HelpField[];
}

/** `angular/src/assets/help/index.json`, written by tools/help/help-tool.mjs build. */
interface DomIndex {
    dom: Record<string, string[]>;
    /** Edit-dialog component selector (lower case) -> the page documenting that screen. */
    hosts?: Record<string, string>;
}

/** What the technical panel can say about a field: its column, that it has none, or nothing yet. */
export interface TechnicalInfo {
    state: 'stored' | 'notStored' | 'loading' | 'failed';
    entity?: string;
    table?: EntitySchemaDto;
    column?: PropertySchemaDto;
}

interface RegisteredPage {
    helpId: string;
    host: HTMLElement;
}

/**
 * Owns the help drawer's state and, more importantly, the mapping from "what the user was
 * pointing at" to "which topic that is".
 *
 * The resolver reads the DOM rather than a registry, which is what lets the same content serve a
 * read-only card screen and an edit form with no per-screen wiring: the read view marks its labels
 * with `data-help-loc="<localization key>"`, the edit form already carries `id="Entity_Property"`
 * from the ASP.NET Zero conventions, and both are declared as aliases in the compiled JSON.
 *
 * Reading the live DOM is also what implements the visibility rule (DESIGN.md §8.1): a field hidden
 * by @if, by a permission or by a feature check is simply not there to be found, so its help is
 * never shown. No second copy of the entitlement rules.
 */
@Injectable({ providedIn: 'root' })
export class HelpService implements OnDestroy {
    private _http = inject(HttpClient);
    private _cache = new Map<string, HelpPageContent>();

    readonly isOpen = signal(false);
    readonly loading = signal(false);
    readonly failed = signal(false);
    readonly content = signal<HelpPageContent | null>(null);
    readonly activeFieldId = signal<string | null>(null);

    /** Ids present in the host screen's DOM right now; null means "show everything". */
    readonly visibleIds = signal<Set<string> | null>(null);

    private _page: RegisteredPage | null = null;

    /**
     * The open dialog the drawer is currently speaking for, when there is one. A modal is not a
     * registered page -- it is recognised by the fields it is showing (see _helpIdFor) -- so a
     * create/edit form gets its own help with no per-screen wiring, exactly as the read views do.
     */
    private _modalPage: RegisteredPage | null = null;

    /**
     * The screen behind the drawer when it registered no [helpPage]: recognised by the edit dialog it
     * hosts (see _screenPageFor). Found again on every press, as the reader may have moved on.
     */
    private _screenPage: RegisteredPage | null = null;
    private _lastHover: Element | null = null;

    /**
     * What the user last clicked, until they move on with the keyboard. Clicking a label focuses its
     * input only when the two are wired together and the input is enabled, so the focus alone would
     * answer for the previous field.
     */
    private _lastClick: Element | null = null;
    private _pendingTokens: string[] = [];
    private _domIndex: Record<string, string[]> | null = null;
    private _hostIndex: Record<string, string> = {};
    private _domIndexLoad: Promise<void> | null = null;

    // -- technical information (DESIGN.md §9) --------------------------------------------------

    private _permission = inject(PermissionCheckerService);
    private _metadata = inject(HelpMetadataServiceProxy);

    /** Storage schemas by entity, null for one that has none; each loaded only when someone asks for it. */
    private readonly _schemas = signal<ReadonlyMap<string, EntitySchemaDto | null>>(new Map());
    private _schemaLoads = new Set<string>();

    /** Topics whose technical panel is open. */
    readonly expandedTechnical = signal<ReadonlySet<string>>(new Set());

    constructor() {
        document.addEventListener('mouseover', this._onMouseOver, true);
        document.addEventListener('mousedown', this._onMouseDown, true);
        document.addEventListener('keydown', this._onKeyDown, true);
    }

    ngOnDestroy(): void {
        document.removeEventListener('mouseover', this._onMouseOver, true);
        document.removeEventListener('mousedown', this._onMouseDown, true);
        document.removeEventListener('keydown', this._onKeyDown, true);
    }

    // -- page registration ---------------------------------------------------------------------

    registerPage(helpId: string, host: HTMLElement): void {
        if (this._page?.helpId !== helpId) {
            // Open technical panels belong to the previous screen's fields.
            this.expandedTechnical.set(new Set());
        }
        this._page = { helpId, host };
    }

    unregisterPage(host: HTMLElement): void {
        if (this._page?.host === host) {
            this._page = null;
            this.close();
        }
    }

    hasPage(): boolean {
        return this._page !== null;
    }

    /** What the drawer is about right now: the dialog in front if it is documented, else the screen. */
    private get _active(): RegisteredPage | null {
        return this._modalPage ?? this._page ?? this._screenPage;
    }

    // -- opening -------------------------------------------------------------------------------

    openPage(): void {
        this.activeFieldId.set(null);
        void this._open();
    }

    /**
     * `tokens` are raw markers in order of preference (`dom:Employee_Code`, `loc:Nationality`,
     * `text:Nationality`) or an explicit canonical id -- never something that needed the alias index to
     * produce. The index only exists after the content request finishes, and the first F1 on a screen
     * necessarily happens before that, so resolving at capture time silently targeted nothing on
     * exactly the press that matters most.
     */
    openField(tokens: string | string[] | null): void {
        this._pendingTokens = [tokens ?? []].flat();
        this.activeFieldId.set(this._resolveTokens(this._pendingTokens));
        void this._open();
    }

    private _resolveTokens(tokens: string[]): string | null {
        const doc = this.content();
        if (!doc) return null;
        for (const token of tokens) {
            const id = token.startsWith('text:')
                ? doc.fields.find((f) => this._labelText(f) === token.slice(5))?.id
                : // One picker per organization level, one box per relationship: `…_OrgLevel3` is documented as `…_OrgLevel#`.
                  doc.aliasIndex[token] ??
                  doc.aliasIndex[token.replace(/\d+$/, '#')] ??
                  (token.includes(':') ? null : token);
            if (id) return id;
        }
        return null;
    }

    /** A field's label as the screen shows it, in the user's language. */
    private _labelText(field: HelpField): string {
        const source = AppConsts.localization.defaultLocalizationSourceName;
        return this._normalize((window as any).abp?.localization?.localize?.(field.label, source) ?? field.label);
    }

    /** Label text without the decoration a form adds: the required star, a trailing colon, spacing. */
    private _normalize(text: string | null | undefined): string {
        return (text ?? '').replace(/\s+/g, ' ').replace(/[\s*:]+$/, '').trim();
    }

    close(): void {
        this.isOpen.set(false);
        // The dialog it was speaking for may be gone by the next press; recognise it again then.
        this._modalPage = null;
        this._screenPage = null;
    }

    toggle(): void {
        this.isOpen() ? this.close() : this.openPage();
    }

    private async _open(): Promise<void> {
        await this._syncModalScope();
        const page = this._active;
        if (!page) return;
        this.isOpen.set(true);
        this._snapshotVisibleFields();
        await this._load(page.helpId);

        // The index exists now, so a marker captured before the fetch can finally be named.
        if (this._pendingTokens.length) {
            this.activeFieldId.set(this._resolveTokens(this._pendingTokens));
            this._pendingTokens = [];
        }
        // The field asked about opens with its table and column shown, for those allowed to see them.
        const target = this.activeFieldId();
        if (target && this.canSeeTechnical() && !this.expandedTechnical().has(target)) this.toggleTechnical(target);
        this._snapshotVisibleFields();
    }

    // -- technical information -----------------------------------------------------------------

    /**
     * Whether to offer the technical panel at all. Checked on the client only to avoid showing a
     * control that would fail -- the server enforces the same permission on every call, which is what
     * actually keeps schema away from people without it.
     */
    canSeeTechnical(): boolean {
        return this._permission.isGranted(TECHNICAL_INFO_PERMISSION);
    }

    isTechnicalOpen(fieldId: string): boolean {
        return this.expandedTechnical().has(fieldId);
    }

    toggleTechnical(fieldId: string): void {
        const next = new Set(this.expandedTechnical());
        if (next.has(fieldId)) next.delete(fieldId);
        else next.add(fieldId);
        this.expandedTechnical.set(next);
        const entity = next.has(fieldId) ? this._columnOf(fieldId)?.entity : null;
        if (entity) void this._loadSchema(entity);
    }

    /** What to show in a field's technical panel right now. */
    technicalInfo(fieldId: string): TechnicalInfo {
        const at = this._columnOf(fieldId);
        if (!at) return { state: 'notStored' };
        const table = this._schemas().get(at.entity);
        if (table === undefined) return { state: 'loading' };
        if (table === null) return { state: 'failed', entity: at.entity };
        const column = table.properties?.find((p) => p.propertyName === at.property);
        return column ? { state: 'stored', table, column } : { state: 'notStored' };
    }

    /** `Employee.NationalityId` on a page about Employee -> the NationalityId property of that entity. */
    private _columnOf(fieldId: string): { entity: string; property: string } | null {
        const doc = this.content();
        const field = doc?.fields.find((f) => f.id === fieldId);
        if (!doc || !field) return null;
        if (field.column !== undefined) return field.column;
        return doc.entity ? { entity: doc.entity, property: fieldId.slice(fieldId.indexOf('.') + 1) } : null;
    }

    /** One request per entity per session, and only for someone who opened a technical panel. */
    private async _loadSchema(entity: string): Promise<void> {
        if (!this.canSeeTechnical() || this._schemas().get(entity) || this._schemaLoads.has(entity)) return;

        this._schemaLoads.add(entity);
        const schema = await new Promise<EntitySchemaDto | null>((resolve) => {
            this._metadata.getEntitySchema(entity).subscribe({
                next: (s) => resolve(s),
                error: () => resolve(null),
            });
        });
        this._schemaLoads.delete(entity);
        this._schemas.set(new Map(this._schemas()).set(entity, schema));
    }

    // -- content loading -----------------------------------------------------------------------

    /** "en-GB" and "en" both resolve to the en content set; anything unknown falls back to en. */
    private _lang(): string {
        const name: string = (window as any).abp?.localization?.currentLanguage?.name || 'en';
        return name.split('-')[0].toLowerCase();
    }

    private async _load(helpId: string): Promise<void> {
        const lang = this._lang();
        const key = `${lang}/${helpId}`;
        const cached = this._cache.get(key);
        if (cached) {
            this.content.set(cached);
            this.failed.set(false);
            return;
        }

        this.loading.set(true);
        this.failed.set(false);
        try {
            let doc = await this._fetch(lang, helpId);
            if (!doc && lang !== 'en') doc = await this._fetch('en', helpId);
            if (!doc) {
                this.failed.set(true);
                this.content.set(null);
                return;
            }
            this._cache.set(key, doc);
            this.content.set(doc);
        } finally {
            this.loading.set(false);
        }
    }

    private _fetch(lang: string, helpId: string): Promise<HelpPageContent | null> {
        const url = `assets/help/${lang}/${helpId}.json`;
        return new Promise((resolve) => {
            this._http.get<HelpPageContent>(url).subscribe({
                next: (doc) => resolve(doc),
                error: () => resolve(null),
            });
        });
    }

    // -- visibility (DESIGN.md §8.1) -----------------------------------------------------------

    /**
     * Which topics the host screen is actually showing. Falls back to null -- meaning "no opinion,
     * render everything" -- when the screen carries no markers at all, so a page that has not been
     * annotated still gets its full help rather than an empty drawer.
     */
    private _snapshotVisibleFields(): void {
        const page = this._active;
        const doc = this.content();
        if (!page) {
            this.visibleIds.set(null);
            return;
        }
        const index = doc?.aliasIndex;
        const found = new Set<string>();

        page.host.querySelectorAll('[data-help-loc]').forEach((el) => {
            const loc = el.getAttribute('data-help-loc');
            const id = index?.[`loc:${loc}`];
            if (id) found.add(id);
            else if (loc) found.add(`loc:${loc}`); // resolved once content arrives
        });
        page.host.querySelectorAll('[id]').forEach((el) => {
            const id = index?.[`dom:${(el as HTMLElement).id}`];
            if (id) found.add(id);
        });

        // A field with no marker of its own -- a grid column, a label wired to nothing -- is on screen when
        // its caption is.
        if (found.size && doc) {
            const captions = new Set<string>();
            page.host.querySelectorAll('label, th, dt, legend, .text-muted').forEach((el) => captions.add(this._normalize(el.textContent)));
            for (const field of doc.fields) if (captions.has(this._labelText(field))) found.add(field.id);
        }

        this.visibleIds.set(found.size ? found : null);
    }

    // -- DOM resolution ------------------------------------------------------------------------

    private _onMouseOver = (e: Event): void => {
        this._lastHover = e.target as Element;
    };

    private _onMouseDown = (e: Event): void => {
        const target = e.target as Element;
        // Reading the drawer is not pointing at a field.
        if (!target.closest?.('help-drawer')) this._lastClick = target;
    };

    private _onKeyDown = (e: KeyboardEvent): void => {
        if (e.key === 'Escape' && this.isOpen()) {
            e.preventDefault();
            e.stopPropagation();
            this.close();
            return;
        }
        const isHelpKey = e.key === 'F1' || (e.altKey && (e.key === 'h' || e.key === 'H'));
        if (!isHelpKey) {
            // Typing or tabbing: from here on the focused control is what the user is at.
            if (!['Control', 'Alt', 'Shift', 'Meta'].includes(e.key)) this._lastClick = null;
            return;
        }

        // A dialog in front answers for itself; otherwise the screen behind it does.
        const scope = this._modalInFront() ?? this._page?.host ?? null;
        if (!scope) {
            // An unannotated screen. F1 is never wanted for the browser's own help, so take it either
            // way, then look for the screen's edit dialog; with none documented, nothing opens.
            e.preventDefault();
            e.stopPropagation();
            void this._openForScreen();
            return;
        }

        // F1 otherwise opens the browser's own help in Chrome and Edge.
        e.preventDefault();
        e.stopPropagation();
        this.openField(this._targetTokens(scope));
    };

    private async _openForScreen(): Promise<void> {
        await this._ensureDomIndex();
        const tokens = this._targetTokens(document.body);
        const page = this._screenPageOf(tokens) ?? this._screenPageFor();
        if (page?.helpId !== this._screenPage?.helpId) this.expandedTechnical.set(new Set());
        this._screenPage = page;
        if (page) this.openField(tokens);
    }

    /**
     * The page documenting the form the pointed-at field is in. A detail screen edits its record straight
     * on the page (a violation type above its steps), and the dialog it hosts is about the lines, so the
     * field's own input id says more than the hosted dialog does.
     */
    private _screenPageOf(tokens: string[]): RegisteredPage | null {
        const id = tokens.find((t) => t.startsWith('dom:') && this._domIndex?.[t.slice(4)])?.slice(4);
        const input = id && document.getElementById(id);
        if (!input) return null;
        const host = input.closest<HTMLElement>('form, .card') ?? document.body;
        const helpId = this._helpIdFor(host);
        return helpId ? { helpId, host } : null;
    }

    /**
     * The first documented edit dialog hosted on the screen. Its host element stays in the DOM while
     * the dialog is closed, and a screen hosts only its own (the employee record renders one section at
     * a time), so finding any one is enough.
     */
    private _screenPageFor(): RegisteredPage | null {
        for (const [selector, helpId] of Object.entries(this._hostIndex)) {
            const host = document.querySelector<HTMLElement>(selector);
            if (host) return { helpId, host: host.parentElement ?? host };
        }
        return null;
    }

    /** Markers for what the user was pointing at: what they clicked, the focused control, or what is hovered. */
    private _targetTokens(scope: HTMLElement): string[] {
        for (const el of [this._lastClick, document.activeElement, this._lastHover]) {
            // The focus rests on the dialog itself until a field is entered, which says nothing.
            if (!el || el === document.body || !scope.contains(el)) continue;
            const tokens = this._tokensFor(el);
            if (tokens.length) return tokens;
        }
        return [];
    }

    // -- dialogs -------------------------------------------------------------------------------

    /**
     * The dialog the user is in, or the topmost one if the focus has wandered. Bootstrap leaves an
     * open dialog as `.modal.show` and AppBsModalDirective stacks them by z-index, so the one in
     * front is the one with the highest.
     */
    private _modalInFront(): HTMLElement | null {
        const active = document.activeElement;
        const start = active && active !== document.body ? active : this._lastHover;
        const own = start?.closest?.('.modal.show') as HTMLElement | null | undefined;
        if (own) return own;

        const open = Array.from(document.querySelectorAll<HTMLElement>('.modal.show'));
        if (!open.length) return null;
        return open.reduce((a, b) => (Number(b.style.zIndex || 0) >= Number(a.style.zIndex || 0) ? b : a));
    }

    /**
     * Works out which page documents the dialog in front, and makes that the drawer's subject.
     *
     * Dialogs are recognised rather than registered: a create/edit form already carries
     * `id="Entity_Property"` on every input from the ASP.NET Zero conventions, and those same ids
     * are aliases in the compiled help, so an index built at compile time can name the page with
     * no markup added to 160-odd modal templates -- and no chance of one being forgotten.
     */
    private async _syncModalScope(): Promise<void> {
        const modal = this._modalInFront();
        if (!modal) {
            this._modalPage = null;
            return;
        }
        if (this._modalPage?.host === modal) return;

        await this._ensureDomIndex();
        const helpId = this._helpIdFor(modal);
        // Open technical panels belong to the fields of whatever the drawer was showing before.
        if (this._modalPage?.helpId !== helpId) this.expandedTechnical.set(new Set());
        // An undocumented dialog falls back to the screen behind it rather than to an empty drawer.
        this._modalPage = helpId ? { helpId, host: modal } : null;
    }

    /**
     * Scores the candidate pages against the ids actually present, rather than taking the first
     * page that matches one: the shared topic pool means `Code` and `NameEn` belong to dozens of
     * pages, and only the weight of a dialog's whole field set separates them.
     */
    private _helpIdFor(scope: HTMLElement): string | null {
        const index = this._domIndex;
        if (!index) return null;

        const score = new Map<string, number>();
        scope.querySelectorAll('[id]').forEach((el) => {
            for (const helpId of index[(el as HTMLElement).id] ?? []) {
                score.set(helpId, (score.get(helpId) ?? 0) + 1);
            }
        });

        let best: string | null = null;
        let bestScore = 0;
        for (const [helpId, n] of score) {
            if (n > bestScore) {
                best = helpId;
                bestScore = n;
            }
        }
        return best;
    }

    /** Loaded once, on the first press that happens over a dialog. */
    private _ensureDomIndex(): Promise<void> {
        this._domIndexLoad ??= new Promise<void>((resolve) => {
            this._http.get<DomIndex>('assets/help/index.json').subscribe({
                next: (index) => {
                    this._domIndex = index?.dom ?? {};
                    this._hostIndex = index?.hosts ?? {};
                    resolve();
                },
                error: () => {
                    this._domIndex = {};
                    resolve();
                },
            });
        });
        return this._domIndexLoad;
    }

    /**
     * Every way to name the field the element belongs to, best first. An input is named by its id; a
     * caption by the input it is `for`, or failing that by its own words; a grid cell by its column
     * heading. The words are what make F1 work on a label nobody wired to anything.
     */
    private _tokensFor(el: Element): string[] {
        const tokens: string[] = [];
        const own = this._markerOn(el);
        if (own) tokens.push(own);

        const caption = el.closest('label, th, dt, legend');
        if (caption) tokens.push(...this._captionTokens(caption));
        else if (el.closest('td')) tokens.push(...this._columnTokens(el.closest('td')!));
        else tokens.push(...this._readOnlyTokens(el), ...this._nearbyLabelTokens(el));

        tokens.push(...this._outwardTokens(el));
        return [...new Set(tokens)];
    }

    private _captionTokens(caption: Element): string[] {
        const tokens: string[] = [];
        const marker = this._markerOn(caption);
        if (marker) tokens.push(marker);
        const control = (caption as HTMLLabelElement).htmlFor || caption.querySelector('input, select, textarea')?.id;
        if (control) tokens.push(`dom:${control}`);
        const text = this._normalize(caption.textContent);
        if (text) tokens.push(`text:${text}`);
        return tokens;
    }

    private _columnTokens(cell: Element): string[] {
        const index = Array.from(cell.parentElement?.children ?? []).indexOf(cell);
        const heading = cell.closest('table')?.querySelectorAll('thead tr:last-child > *')[index];
        return heading ? this._captionTokens(heading) : [];
    }

    /** A read-only header draws "Code" over "E-100" as two plain lines: either one names the field. */
    private _readOnlyTokens(el: Element): string[] {
        if (el.childElementCount) return [];
        return [el, el.previousElementSibling]
            .map((e) => this._normalize(e?.textContent))
            .filter((text) => text && text.length < 80)
            .map((text) => `text:${text}`);
    }

    /** The label in the closest box around the control that has one -- unless it has several to choose from. */
    private _nearbyLabelTokens(control: Element): string[] {
        let box = control.parentElement;
        for (let i = 0; box && i < 4; i++, box = box.parentElement) {
            const labels = box.querySelectorAll('label');
            if (labels.length) return labels.length === 1 ? this._captionTokens(labels[0]) : [];
        }
        return [];
    }

    /**
     * Walk outwards from the pointed-at element. A description list is the awkward case: the
     * marker sits on the `<dt>` but the pointer is usually over the `<dd>` beside it, which is a
     * sibling rather than a descendant.
     */
    private _outwardTokens(el: Element): string[] {
        const tokens: string[] = [];
        for (let node: Element | null = el; node && node !== document.body; node = node.parentElement) {
            const direct = this._markerOn(node);
            if (direct) tokens.push(direct);

            if (node.tagName === 'DD') {
                let prev = node.previousElementSibling;
                while (prev && prev.tagName !== 'DT') prev = prev.previousElementSibling;
                if (prev) tokens.push(...this._captionTokens(prev));
            }
        }
        return tokens;
    }

    /** Reads markers only -- no index lookup, so this works before content has loaded. */
    private _markerOn(node: Element): string | null {
        const loc = node.getAttribute('data-help-loc');
        if (loc) return `loc:${loc}`;

        const explicit = node.getAttribute('data-help');
        if (explicit) return explicit;

        const domId = (node as HTMLElement).id;
        // Only ids shaped like the ASP.NET Zero convention; every screen is full of other ids.
        if (domId && /^[A-Za-z][A-Za-z0-9]*_[A-Za-z][A-Za-z0-9]*$/.test(domId)) return `dom:${domId}`;

        return null;
    }
}
