/**
 * One line-icon style for every menu entry.
 *
 * The menu is defined with Flaticon classes (app-navigation.service.ts), whose glyphs mix filled and outlined
 * drawings. The menu's names, order and structure are not touched: only the drawing beside each name is
 * swapped, here, for the PrimeIcons outline that means the same thing. PrimeIcons is the set the rest of the
 * application already uses for buttons and row actions, so menus and screens now share one style.
 *
 * An icon that is not in the table is shown as it is.
 */
const LINE_ICONS: Record<string, string> = {
    'flaticon-alarm': 'pi pi-bell',
    'flaticon-analytics': 'pi pi-chart-bar',
    'flaticon-app': 'pi pi-th-large',
    'flaticon-book': 'pi pi-book',
    'flaticon-calendar': 'pi pi-calendar',
    'flaticon-calendar-1': 'pi pi-calendar',
    'flaticon-calendar-2': 'pi pi-calendar-plus',
    'flaticon-calendar-3': 'pi pi-calendar-clock',
    'flaticon-chat-2': 'pi pi-comments',
    'flaticon-clock-2': 'pi pi-clock',
    'flaticon-cogwheel-2': 'pi pi-cog',
    'flaticon-coins': 'pi pi-wallet',
    'flaticon-doc': 'pi pi-file',
    'flaticon-download': 'pi pi-download',
    'flaticon-earth-globe': 'pi pi-globe',
    'flaticon-edit': 'pi pi-pencil',
    'flaticon-file-2': 'pi pi-file',
    'flaticon-folder-1': 'pi pi-folder',
    'flaticon-gift': 'pi pi-gift',
    'flaticon-home': 'pi pi-home',
    'flaticon-interface-8': 'pi pi-sliders-h',
    'flaticon-interface-9': 'pi pi-print',
    'flaticon-laptop': 'pi pi-desktop',
    'flaticon-line-graph': 'pi pi-chart-line',
    'flaticon-list': 'pi pi-list',
    'flaticon-list-3': 'pi pi-list',
    'flaticon-lock': 'pi pi-lock',
    'flaticon-logout': 'pi pi-sign-out',
    'flaticon-mail-1': 'pi pi-envelope',
    'flaticon-map': 'pi pi-map',
    'flaticon-map-location': 'pi pi-map-marker',
    'flaticon-medal': 'pi pi-trophy',
    'flaticon-medical': 'pi pi-heart',
    'flaticon-multimedia': 'pi pi-video',
    'flaticon-network': 'pi pi-sitemap',
    'flaticon-notepad': 'pi pi-clipboard',
    'flaticon-paper-plane': 'pi pi-send',
    'flaticon-piggy-bank': 'pi pi-money-bill',
    'flaticon-placeholder-3': 'pi pi-map-marker',
    'flaticon-price-tag': 'pi pi-tag',
    'flaticon-questions-circular-button': 'pi pi-question-circle',
    'flaticon-refresh': 'pi pi-sync',
    'flaticon-safe-shield-protection': 'pi pi-shield',
    'flaticon-security': 'pi pi-shield',
    'flaticon-settings': 'pi pi-cog',
    'flaticon-shapes': 'pi pi-objects-column',
    'flaticon-share': 'pi pi-share-alt',
    'flaticon-squares': 'pi pi-th-large',
    'flaticon-stopwatch': 'pi pi-stopwatch',
    'flaticon-suitcase': 'pi pi-briefcase',
    'flaticon-tabs': 'pi pi-clone',
    'flaticon-time': 'pi pi-clock',
    'flaticon-time-2': 'pi pi-clock',
    'flaticon-time-3': 'pi pi-history',
    'flaticon-user': 'pi pi-user',
    'flaticon-user-add': 'pi pi-user-plus',
    'flaticon-user-ok': 'pi pi-id-card',
    'flaticon-users': 'pi pi-users',
    'flaticon-warning': 'pi pi-exclamation-triangle',
    'flaticon2-cardiogram': 'pi pi-wave-pulse',
    'flaticon2-checking': 'pi pi-check-square',
    'flaticon2-world': 'pi pi-globe',
};

/** The line icon for a menu icon class; the class itself when there is no line icon for it. */
export function menuLineIcon(icon: string | null | undefined): string {
    const key = (icon ?? '').trim();

    return LINE_ICONS[key] ?? key;
}

/** Every Flaticon class the table covers, for the test that checks the menu against it. */
export const MENU_LINE_ICON_KEYS = Object.keys(LINE_ICONS);
