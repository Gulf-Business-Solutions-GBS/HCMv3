/** A screen as the global search sees it. */
export interface SearchableScreen {
    /** The caption the user reads. */
    name: string;
    /** The localization key, e.g. EmployeeLoans: lets somebody on the Arabic menu search in English too. */
    key: string;
    route: string;
    /** Captions of the groups above it, outermost first. */
    path: string[];
    code?: string;
}

/**
 * Words that mean the same thing to a user, including the ones legacy HRMS used for what is now called
 * something else. Typing any word of a row finds screens named with any other.
 */
const SYNONYMS: string[][] = [
    ['indemnity', 'gratuity', 'eosb', 'end of service'],
    ['leave', 'absence', 'vacation'],
    ['exit', 'separation', 'resignation', 'termination', 'end of service'],
    ['violation', 'disciplinary', 'penalty'],
    ['announcement', 'news'],
    ['department', 'organization unit', 'org unit'],
    ['duty', 'shift'],
    ['dependant', 'dependent', 'family'],
    ['licence', 'license'],
    ['delegation', 'user proxy', 'proxy'],
    ['ticket', 'airfare'],
    ['residency', 'visa', 'iqama'],
    ['punch', 'time event'],
    ['insurance', 'medical'],
    ['appraisal', 'evaluation'],
    ['on hold', 'suspend'],
];

const normalize = (text: string) =>
    (text || '')
        .toLowerCase()
        .replace(/[^\p{L}\p{N}]+/gu, ' ')
        .trim();

const splitKey = (key: string) => normalize((key || '').replace(/([a-z])([A-Z])/g, '$1 $2'));

/** "wage type" has to find "Wagetypes", so spaces are ignored in the comparison as well as respected. */
const contains = (text: string, word: string) => text.includes(word) || text.replace(/ /g, '').includes(word.replace(/ /g, ''));

const startsAWord = (text: string, word: string) => (' ' + text).includes(' ' + word);

/**
 * How good a match is, lower being better, or null for none. Name first, then what the screen is also known
 * as, then where it sits, then its address -- so "payroll" lists screens called payroll before
 * everything that merely lives in Payroll Management.
 */
function rank(screen: SearchableScreen, query: string, meanings: string[][]): number | null {
    const name = normalize(screen.name);
    const code = normalize(screen.code);

    if (name === query || (code && code === query)) {
        return 0;
    }
    if (name.startsWith(query)) {
        return 1;
    }

    const words = query.split(' ');
    if (words.every((word) => startsAWord(name, word))) {
        return 2;
    }
    if (contains(name, query) || words.every((word) => name.includes(word))) {
        return 3;
    }
    if (code && code.includes(query)) {
        return 4;
    }

    const known = name + ' ' + splitKey(screen.key);
    if (meanings.every((alternatives) => alternatives.some((word) => startsAWord(known, word)))) {
        return 5;
    }

    const place = known + ' ' + normalize(screen.path.join(' '));
    if (meanings.every((alternatives) => alternatives.some((word) => startsAWord(place, word)))) {
        return 6;
    }

    return screen.route.toLowerCase().includes(query.replace(/ /g, '-')) ? 7 : null;
}

/** Each thing the user typed, with every other way of saying it. A phrase in SYNONYMS counts as one thing. */
function meaningsOf(query: string): string[][] {
    let rest = ' ' + query + ' ';
    const meanings: string[][] = [];

    for (const row of SYNONYMS) {
        const words = row.map(normalize);
        const typed = words.filter((word) => rest.includes(' ' + word + ' ') || rest.includes(' ' + word + 's '));
        if (typed.length) {
            meanings.push(words);
            typed.forEach((word) => (rest = rest.replace(' ' + word + 's ', ' ').replace(' ' + word + ' ', ' ')));
        }
    }

    return [...meanings, ...rest.trim().split(' ').filter(Boolean).map((word) => [word])];
}

/** The screens matching what was typed, best first. */
export function searchScreens<T extends SearchableScreen>(screens: T[], text: string, limit: number): T[] {
    const query = normalize(text);
    if (!query) {
        return [];
    }

    const meanings = meaningsOf(query);

    return screens
        .map((screen) => ({ screen, score: rank(screen, query, meanings) }))
        .filter((match): match is { screen: T; score: number } => match.score !== null)
        .sort((a, b) => a.score - b.score)
        .slice(0, limit)
        .map((match) => match.screen);
}
