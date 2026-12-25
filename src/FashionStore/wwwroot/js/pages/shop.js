/* Mağaza. Filterin vəziyyəti URL-dədir (?gender=women&category=jeans&page=2),
   ona görə nəticə paylaşıla bilir və MVC-də eyni parametrlər action-a düşür. */
document.addEventListener('DOMContentLoaded', () => {
  const { ProductService, components, categories, colors, genders, sizeOrder, utils } = Fashion;
  const form = document.getElementById('filterForm');
  const searchInput = document.getElementById('shopSearch');
  const sortSelect = document.getElementById('sortSelect');
  const grid = document.getElementById('productGrid');
  const el = (id) => document.getElementById(id);

  let state = fromUrl(location.search);

  function fromUrl(search) {
    const params = new URLSearchParams(search);
    const number = (key) => (params.get(key) ? Math.max(0, Number(params.get(key)) || 0) : null);
    const gender = genders[params.get('gender')] ? params.get('gender') : '';
    return {
      gender,
      categories: params.getAll('category').filter((c) => categories[c] && (!gender || categories[c].genders.includes(gender))),
      sizes: params.getAll('size').filter((s) => sizeOrder.includes(s)),
      colors: params.getAll('color').filter((c) => colors[c]),
      minPrice: number('minPrice'),
      maxPrice: number('maxPrice'),
      onlyNew: params.get('new') === 'true',
      onlySale: params.get('sale') === 'true',
      q: params.get('q') || '',
      sort: params.get('sort') || 'newest',
      page: Number(params.get('page')) || 1
    };
  }

  function toQuery(s) {
    const params = new URLSearchParams();
    if (s.gender) params.set('gender', s.gender);
    s.categories.forEach((v) => params.append('category', v));
    s.sizes.forEach((v) => params.append('size', v));
    s.colors.forEach((v) => params.append('color', v));
    if (s.minPrice != null) params.set('minPrice', s.minPrice);
    if (s.maxPrice != null) params.set('maxPrice', s.maxPrice);
    if (s.onlyNew) params.set('new', 'true');
    if (s.onlySale) params.set('sale', 'true');
    if (s.q) params.set('q', s.q);
    if (s.sort !== 'newest') params.set('sort', s.sort);
    if (s.page > 1) params.set('page', s.page);
    return params.toString();
  }

  function apply(changes, { scroll = false, replace = false } = {}) {
    state = { ...state, page: 1, ...changes };
    const query = toQuery(state);
    try {
      history[replace ? 'replaceState' : 'pushState'](null, '', query ? `?${query}` : location.pathname);
    } catch { /* file:// altında tarixçə qadağandır, filter yenə işləyir */ }
    render();
    if (scroll) el('shopTop').scrollIntoView();
  }

  // ----- Filter paneli -----
  const check = (name, value, label, checked, extra = '') =>
    `<label class="check"><input type="checkbox" name="${name}" value="${value}"${checked ? ' checked' : ''}>${extra}${label}</label>`;

  function renderFilters() {
    el('categoryOptions').innerHTML = Object.entries(categories)
      .filter(([, c]) => !state.gender || c.genders.includes(state.gender))
      .map(([id, c]) => check('category', id, c.name, state.categories.includes(id))).join('');
    el('colorOptions').innerHTML = Object.entries(colors)
      .map(([id, c]) => check('color', id, c.name, state.colors.includes(id), `<span class="check__swatch" style="--swatch:${c.hex}"></span>`)).join('');
    el('sizeOptions').innerHTML = sizeOrder
      .map((s) => `<label class="size-option"><input type="checkbox" name="size" value="${s}"${state.sizes.includes(s) ? ' checked' : ''}><span>${s}</span></label>`).join('');
    form.elements.new.checked = state.onlyNew;
    form.elements.sale.checked = state.onlySale;
    form.elements.minPrice.value = state.minPrice ?? '';
    form.elements.maxPrice.value = state.maxPrice ?? '';
  }

  function readForm() {
    const data = new FormData(form);
    const number = (key) => (data.get(key) === '' ? null : Math.max(0, Number(data.get(key))));
    let [minPrice, maxPrice] = [number('minPrice'), number('maxPrice')];
    if (minPrice != null && maxPrice != null && minPrice > maxPrice) [minPrice, maxPrice] = [maxPrice, minPrice];
    return {
      categories: data.getAll('category'), sizes: data.getAll('size'), colors: data.getAll('color'),
      minPrice, maxPrice, onlyNew: data.has('new'), onlySale: data.has('sale')
    };
  }

  // ----- Aktiv filterlər -----
  function activeFilters() {
    const without = (key, value) => ({ [key]: state[key].filter((v) => v !== value) });
    const chips = [
      ...state.categories.map((c) => [categories[c].name, without('categories', c)]),
      ...state.sizes.map((s) => [`Ölçü ${s}`, without('sizes', s)]),
      ...state.colors.map((c) => [colors[c].name, without('colors', c)])
    ];
    if (state.minPrice != null) chips.push([`${state.minPrice} AZN-dən`, { minPrice: null }]);
    if (state.maxPrice != null) chips.push([`${state.maxPrice} AZN-dək`, { maxPrice: null }]);
    if (state.onlyNew) chips.push(['Yenilər', { onlyNew: false }]);
    if (state.onlySale) chips.push(['Endirimdə', { onlySale: false }]);
    if (state.q) chips.push([`“${state.q}”`, { q: '' }]);
    return chips;
  }

  function renderChips() {
    const container = el('activeFilters');
    const chips = activeFilters();
    container.replaceChildren(...chips.map(([label, changes]) => {
      const button = document.createElement('button');
      button.type = 'button';
      button.textContent = label;
      button.setAttribute('aria-label', `${label}: filteri sil`);
      button.addEventListener('click', () => apply(changes));
      return button;
    }));
    el('openFilters').textContent = chips.length ? `Filterlər (${chips.length})` : 'Filterlər';
  }

  function heading() {
    if (state.q) return `“${state.q}” üzrə nəticələr`;
    const category = state.categories.length === 1 ? categories[state.categories[0]].name : '';
    const gender = genders[state.gender] || '';
    if (category) return gender ? `${gender}: ${category}` : category;
    if (state.onlySale) return gender ? `${gender}: endirim` : 'Endirim';
    if (state.onlyNew) return gender ? `${gender}: yenilər` : 'Yenilər';
    return gender ? `${gender} kolleksiyası` : 'Bütün məhsullar';
  }

  function renderPagination({ page, totalPages }) {
    const link = (target, label, aria) => `<a href="?${toQuery({ ...state, page: target })}" data-page="${target}" aria-label="${aria}">${label}</a>`;
    const pages = Array.from({ length: totalPages }, (_, i) => i + 1);
    el('pagination').innerHTML = totalPages < 2 ? '' : [
      page > 1 ? link(page - 1, 'Əvvəlki', 'Əvvəlki səhifə') : '',
      ...pages.map((n) => (n === page ? `<span aria-current="page">${n}</span>` : link(n, n, `Səhifə ${n}`))),
      page < totalPages ? link(page + 1, 'Növbəti', 'Növbəti səhifə') : ''
    ].join('');
  }

  async function render() {
    const result = await ProductService.search(state);
    renderFilters();
    renderChips();
    if (document.activeElement !== searchInput) searchInput.value = state.q;
    sortSelect.value = state.sort;
    if (!sortSelect.value) sortSelect.value = 'newest';

    const title = heading();
    el('shopTitle').textContent = title;
    document.title = `${title} | NARIN`;
    el('resultCount').textContent = `${result.totalCount} məhsul`;
    el('applyFilters').textContent = `Göstər (${result.totalCount})`;

    document.querySelectorAll('[data-gender]').forEach((a) => {
      if (a.dataset.gender === state.gender) a.setAttribute('aria-current', 'page');
      else a.removeAttribute('aria-current');
    });

    if (result.items.length) components.renderProducts(grid, result.items);
    grid.hidden = !result.items.length;
    el('emptyResult').hidden = Boolean(result.items.length);
    renderPagination(result);
  }

  // ----- Hadisələr -----
  function onFilterChange({ target }) {
    apply(readForm());
    // Panel yenidən çəkilir, klaviatura fokusu itməsin
    form.querySelector(`[name="${target.name}"][value="${CSS.escape(target.value)}"]`)?.focus({ preventScroll: true });
  }
  form.addEventListener('change', onFilterChange);
  form.addEventListener('submit', (event) => event.preventDefault());
  searchInput.addEventListener('input', utils.debounce(() => apply({ q: searchInput.value.trim() }, { replace: true }), 250));
  sortSelect.addEventListener('change', () => apply({ sort: sortSelect.value }));

  document.addEventListener('click', (event) => {
    if (event.target.closest('[data-reset-filters]')) {
      searchInput.value = '';
      apply({ categories: [], sizes: [], colors: [], minPrice: null, maxPrice: null, onlyNew: false, onlySale: false, q: '' });
    }
    if (event.ctrlKey || event.metaKey || event.shiftKey) return;
    const page = event.target.closest('[data-page]');
    if (page) { event.preventDefault(); apply({ page: Number(page.dataset.page) }, { scroll: true }); }
    const tab = event.target.closest('[data-gender]');
    if (tab) {
      event.preventDefault();
      const gender = tab.dataset.gender;
      apply({ gender, categories: state.categories.filter((c) => !gender || categories[c].genders.includes(gender)) });
    }
  });
  window.addEventListener('popstate', () => { state = fromUrl(location.search); render(); });

  render();
});
