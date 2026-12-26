/** What kind of screen a search result is. Shown as a coloured tag, so results can be told apart at a glance. */
export type ScreenType = 'master' | 'transaction' | 'report' | 'dashboard' | 'settings' | 'controlPanel' | 'engine';

/** What the search knows about a screen without asking the server. */
export interface TypedScreen {
    route: string;
    /** The screen's localization key, e.g. PayrollDashboard. */
    key: string;
    /** Localization keys of the menu groups above it, outermost first. */
    pathKeys: string[];
    /** The module the screen catalogue files it under, e.g. GeneralMasterInfo. */
    module?: string;
}

/** The localization key of each tag's caption. */
export const SCREEN_TYPE_LABELS: Record<ScreenType, string> = {
    master: 'Master',
    transaction: 'Transaction',
    report: 'Report',
    dashboard: 'Dashboard',
    settings: 'Settings',
    controlPanel: 'ControlPanel',
    engine: 'Engine',
};

/** Catalogue modules that hold administration screens wherever the menu puts them. */
const CONTROL_PANEL_MODULES = new Set([
    'Administration',
    'SystemSecurity',
    'Workflow',
    'ReportManagement',
    'ImportExport',
    'GoLiveSetup',
    'BusinessRules',
    'Tenant',
    'Tenants',
    'Editions',
]);

/** A screen that runs a calculation over many employees but is not called an engine in its address. */
const ENGINE_SCREENS = new Set(['costing-file']);

/** Settings pages whose address does not say so. */
const SETTINGS_SCREENS = new Set(['ui-customization']);

/** Menu groups that hold nothing but lookup data. */
const MASTER_GROUPS = new Set(['Settings', 'ReferenceData']);

/** A list of these is a lookup table, whatever module it is in: leave types, risk statuses, ticket classes. */
const MASTER_ENDINGS =
    /-(types|statuses|categories|reasons|groups|classes|severities|natures|impacts|possibilities|brands|models|ratings|rules|fields)$/;

/**
 * Lookup screens that neither a menu group nor their name gives away. They are in the modules that have no
 * sub-menus, where masters and transactions stand side by side. A screen tagged wrongly is corrected here.
 */
const MASTER_SCREENS = new Set([
    'account-infos',
    'beds',
    'buildings',
    'competencies',
    'cost-elements',
    'education-certificates',
    'education-degrees',
    'first-aid-boxes',
    'first-aid-medicines',
    'flats',
    'floors',
    'gate-pass-vendors',
    'hotels',
    'impact-of-losses',
    'interview-questions',
    'job-families',
    'job-functions',
    'job-responsibilities',
    'locations',
    'nine-box-mappings',
    'pool-cars',
    'positions',
    'projects',
    'rankings',
    'readinesses',
    'reason-for-leavings',
    'risk-of-losses',
    'rooms',
    'safety-checklists',
    'skills',
    'talent-pools',
    'training-courses',
    'travel-airlines',
    'travel-destinations',
    'travel-per-diems',
]);

/**
 * The kind of a screen, worked out from where it is: its address, its name, its place in the menu and its
 * module in the screen catalogue. The first rule that fits decides, and what fits none is a transaction --
 * the day-to-day screens are the ones with nothing in common but that.
 */
export function screenTypeOf(screen: TypedScreen): ScreenType {
    const route = (screen.route || '').split('?')[0].toLowerCase();
    const page = route.split('/').filter(Boolean).pop() ?? '';
    const groups = screen.pathKeys ?? [];

    if (page.endsWith('-engine') || ENGINE_SCREENS.has(page)) {
        return 'engine';
    }

    if (screen.module === 'Dashboards' || /(Dashboard|Home)$/.test(screen.key || '') || page.endsWith('dashboard')) {
        return 'dashboard';
    }

    if (screen.module === 'Reports' || route.includes('/reports/') || groups.some((group) => group.endsWith('Reports'))) {
        return 'report';
    }

    if (screen.module === 'SystemSettings' || page.endsWith('settings') || SETTINGS_SCREENS.has(page)) {
        return 'settings';
    }

    if (
        screen.module === 'GeneralMasterInfo' ||
        groups.some((group) => MASTER_GROUPS.has(group)) ||
        MASTER_ENDINGS.test(page) ||
        MASTER_SCREENS.has(page) ||
        (isOrganization(screen) && !route.includes('/org-charts/'))
    ) {
        return 'master';
    }

    if (groups[0] === 'Administration' || CONTROL_PANEL_MODULES.has(screen.module ?? '')) {
        return 'controlPanel';
    }

    return 'transaction';
}

/** Departments, job titles, work locations, cost centres: the company's structure, which everything else looks up. */
function isOrganization(screen: TypedScreen): boolean {
    return screen.module === 'OrganizationManagement' || screen.pathKeys?.[0] === 'OrganizationManagement';
}
