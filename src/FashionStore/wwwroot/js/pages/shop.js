/* Mağaza. Filter, sıralama və səhifələmə serverdədir, vəziyyət URL-dədir.
   Bu skript yalnız səhifəni tam yeniləmədən nəticəni dəyişir; onsuz da linklər və form işləyir. */
document.addEventListener('DOMContentLoaded', () => {
  const { components, utils } = Fashion;
  const form = document.getElementById('filterForm');
  const searchInput = document.getElementById('shopSearch');
  const sortSelect = document.getElementById('sortSelect');
  let request;

  function formUrl() {
    const params = new URLSearchParams([...new FormData(form)].filter(([key, value]) => value.trim() && !(key === 'sort' && value === 'newest')));
    return params.toString() ? `${form.action}?${params}` : form.action;
  }

  /** history: 'push', 'replace' və ya null (geri/irəli düyməsi). */
  async function load(url, history = 'push') {
    request?.abort();
    const current = request = new AbortController();
    let page;
    try {
      page = new DOMParser().parseFromString(await Fashion.request(url, { signal: current.signal }), 'text/html');
    } catch (error) {
      if (current !== request) return false; // daha yeni sorğu var
      const message = Fashion.errorText(error, '');
      if (message) components.toast(message);
      else if (error.name !== 'AbortError') location.assign(url);
      return false;
    }
    if (current !== request) return false;
    if (history) window.history[`${history}State`](null, '', url);

    // Filter paneli yenidən çəkilir, klaviatura fokusu və açıq panel qalır
    const focused = form.contains(document.activeElement) ? document.activeElement : null;
    document.querySelectorAll('[data-shop-part]').forEach((part) => {
      part.innerHTML = page.querySelector(`[data-shop-part="${part.dataset.shopPart}"]`).innerHTML;
    });
    if (focused?.name) {
      const value = focused.type === 'checkbox' ? `[value="${CSS.escape(focused.value)}"]` : '';
      form.querySelector(`[name="${focused.name}"]${value}`)?.focus({ preventScroll: true });
    }
    document.title = page.title;
    if (document.activeElement !== searchInput) searchInput.value = page.getElementById('shopSearch').value;
    sortSelect.value = page.getElementById('sortSelect').value;
    components.syncWishlist();
    return true;
  }

  form.addEventListener('change', () => load(formUrl()));
  form.addEventListener('submit', (event) => { event.preventDefault(); load(formUrl()); });
  sortSelect.addEventListener('change', () => load(formUrl()));
  searchInput.addEventListener('input', utils.debounce(() => load(formUrl(), 'replace'), 300));

  document.addEventListener('click', async (event) => {
    const link = event.target.closest('a[data-shop-link]');
    if (!link || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
    event.preventDefault();
    if (await load(link.href) && link.dataset.shopLink === 'page') document.getElementById('shopTop').scrollIntoView();
  });
  window.addEventListener('popstate', () => load(location.href, null));
});
