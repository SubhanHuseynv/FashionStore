/* Bütün səhifələrdə işləyən davranış: header, dialoqlar, axtarış, sayğaclar, newsletter. */
document.addEventListener('DOMContentLoaded', () => {
  const { utils, config, components, CartService, WishlistService, ProductService } = Fashion;

  // ----- Header: hero üzərində şəffaf, sürüşdürəndə ağ -----
  const header = document.getElementById('siteHeader');
  const onScroll = () => header.classList.toggle('is-solid', window.scrollY > 40);
  window.addEventListener('scroll', onScroll, { passive: true });
  onScroll();

  // ----- Dialoqlar (mobil menyu, axtarış, filter, ölçü cədvəli) -----
  document.addEventListener('click', (event) => {
    const opener = event.target.closest('[data-open-dialog]');
    if (opener) {
      const dialog = document.getElementById(opener.dataset.openDialog);
      dialog.showModal();
      dialog.querySelector('input[type="search"]')?.focus();
      return;
    }
    if (event.target.closest('[data-close-dialog]')) event.target.closest('dialog').close();
    else if (event.target instanceof HTMLDialogElement) event.target.close(); // arxa fona klik
  });

  // ----- Sayğaclar -----
  function renderCount(selector, count) {
    document.querySelectorAll(selector).forEach((el) => {
      el.textContent = count;
      el.hidden = count === 0;
    });
  }
  const renderCounts = () => {
    renderCount('[data-cart-count]', CartService.count());
    renderCount('[data-wishlist-count]', WishlistService.count());
  };
  document.addEventListener('cart:changed', renderCounts);
  document.addEventListener('wishlist:changed', renderCounts);
  // Başqa tabda edilən dəyişikliklər
  window.addEventListener('storage', ({ key }) => {
    if (key === config.storageKeys.cart) document.dispatchEvent(new CustomEvent('cart:changed'));
    if (key === config.storageKeys.wishlist) document.dispatchEvent(new CustomEvent('wishlist:changed'));
  });
  renderCounts();

  // ----- İstək düymələri (kartlar və məhsul səhifəsi) -----
  document.addEventListener('click', (event) => {
    const button = event.target.closest('[data-wishlist-toggle]');
    if (!button) return;
    const id = Number(button.dataset.wishlistToggle);
    const added = WishlistService.toggle(id);
    document.querySelectorAll(`[data-wishlist-toggle="${id}"]`).forEach((b) => b.setAttribute('aria-pressed', String(added)));
    if (added) components.toast('İstək siyahısına əlavə olundu.', { href: config.routes.wishlist, text: 'Siyahıya bax' });
    else components.toast('İstək siyahısından silindi.');
  });

  // ----- Canlı axtarış -----
  const searchInput = document.querySelector('#searchDialog input');
  const searchResults = document.getElementById('searchResults');
  searchInput.addEventListener('input', utils.debounce(async () => {
    const q = searchInput.value.trim();
    if (q.length < 2) { searchResults.innerHTML = ''; return; }
    const { items, totalCount } = await ProductService.search({ q, pageSize: 4 });
    searchResults.innerHTML = totalCount
      ? `<div class="product-grid product-grid--4">${items.map(components.productCard).join('')}</div>
         <a class="link-btn" href="${config.routes.shop}?q=${encodeURIComponent(q)}">Bütün nəticələr (${totalCount})</a>`
      : `<p>“${utils.escape(q)}” üzrə məhsul tapılmadı.</p>`;
  }, 200));

  // ----- Newsletter -----
  Fashion.forms.bind(document.getElementById('newsletterForm'), { Email: 'email' }, (data, form) => {
    Fashion.storage.write(config.storageKeys.newsletter, true);
    form.reset();
    form.querySelector('.form-status').textContent = 'Təşəkkür edirik, abunəliyiniz qeydə alındı.';
  });
});

// Yüklənməyən şəkil əvəzinə neytral placeholder
document.addEventListener('error', ({ target }) => {
  if (!(target instanceof HTMLImageElement) || target.dataset.failed) return;
  target.dataset.failed = 'true';
  target.removeAttribute('srcset');
  target.src = `${Fashion.config.assetRoot}images/placeholder.svg`;
}, true);
