import { ERAS, EVENTS, SOURCE_LABELS, Source, TimelineEvent } from '../Data/WitcherTimelineData';

type Filter = Source | 'all';

const STORAGE_KEY = 'wt-filter';

const escapeHtml = (s: string): string =>
    s.replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c] as string));

// Lowercase and strip accents so "Cacería" matches "caceria"
const normalize = (s: string): string =>
    s.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase();

// Same length as the input (accent stripping keeps indexes aligned for these texts)
function highlight(text: string, term: string): string {
    if (!term) return escapeHtml(text);
    const i = normalize(text).indexOf(term);
    if (i < 0) return escapeHtml(text);
    return escapeHtml(text.slice(0, i)) +
        '<mark>' + escapeHtml(text.slice(i, i + term.length)) + '</mark>' +
        escapeHtml(text.slice(i + term.length));
}

/** Interactive Witcher timeline: filter by source and search by text. */
export class WitcherTimeline {
    private filter: Filter = 'all';

    constructor(private readonly root: HTMLElement) {
        this.filter = this.loadFilter();
        this.root.innerHTML = `
            <div class="wt-bar">
                <div class="wt-chips" role="group" aria-label="Fuente">
                    <button data-filter="all">Todo</button>
                    <button data-filter="libro">Libros</button>
                    <button data-filter="juego">Juegos</button>
                    <button data-filter="lore">Lore antiguo</button>
                </div>
                <input class="wt-search" type="search" placeholder="Buscar: Ciri, Nilfgaard, Cacería…" aria-label="Buscar en la cronología">
            </div>
            <nav class="wt-eras" aria-label="Épocas">
                ${ERAS.map(e => `<a href="#wt-${e.id}">${e.name}</a>`).join('')}
            </nav>
            <div class="wt-body"></div>
            <p class="wt-empty" hidden>Nada coincide con esa búsqueda.</p>
            <p class="wt-count"></p>`;

        this.root.querySelectorAll<HTMLButtonElement>('.wt-chips button').forEach(button =>
            button.addEventListener('click', () => {
                this.filter = button.dataset.filter as Filter;
                this.saveFilter();
                this.render();
            }));
        this.search.addEventListener('input', () => this.render());
        this.render();
    }

    private get search(): HTMLInputElement {
        return this.root.querySelector('.wt-search') as HTMLInputElement;
    }

    private loadFilter(): Filter {
        try {
            const stored = localStorage.getItem(STORAGE_KEY);
            if (stored && stored in SOURCE_LABELS) return stored as Source;
        } catch { /* storage unavailable */ }
        return 'all';
    }

    private saveFilter(): void {
        try { localStorage.setItem(STORAGE_KEY, this.filter); } catch { /* storage unavailable */ }
    }

    private matches(e: TimelineEvent, term: string): boolean {
        if (this.filter !== 'all' && e.source !== this.filter) return false;
        return !term || normalize([e.date, e.title, e.description, e.work].join(' ')).includes(term);
    }

    private renderEvent(e: TimelineEvent, term: string): string {
        return `<li class="wt-ev${e.key ? ' wt-key' : ''}">
            <div class="wt-date">${highlight(e.date, term)}</div>
            <div class="wt-dot"></div>
            <div class="wt-content">
                <h4>${highlight(e.title, term)}</h4>
                <p>${highlight(e.description, term)}</p>
                <div class="wt-tags">
                    <span class="wt-src-${e.source}">${SOURCE_LABELS[e.source]}</span>${e.work ? `<span>${escapeHtml(e.work)}</span>` : ''}
                </div>
            </div>
        </li>`;
    }

    private render(): void {
        const term = normalize(this.search.value.trim());
        let shown = 0;

        const html = ERAS.map(era => {
            const rows = EVENTS.filter(e => e.eraId === era.id && this.matches(e, term));
            shown += rows.length;
            if (!rows.length) return '';
            return `<section class="wt-era" id="wt-${era.id}">
                <header><h3>${era.name}</h3><span class="wt-span">${era.span}</span><p>${era.lede}</p></header>
                <ol class="wt-list">${rows.map(e => this.renderEvent(e, term)).join('')}</ol>
            </section>`;
        }).join('');

        (this.root.querySelector('.wt-body') as HTMLElement).innerHTML = html;
        (this.root.querySelector('.wt-empty') as HTMLElement).hidden = shown > 0;
        (this.root.querySelector('.wt-count') as HTMLElement).textContent = `${shown} de ${EVENTS.length} acontecimientos`;
        this.root.querySelectorAll<HTMLButtonElement>('.wt-chips button').forEach(b =>
            b.setAttribute('aria-pressed', String(b.dataset.filter === this.filter)));
    }
}
