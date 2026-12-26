/* Bütün səhifələrdə işləyən davranış: header, dialoqlar, axtarış, sayğaclar, newsletter. */
document.addEventListener('DOMContentLoaded', () => {
  const { utils, config, components, CartService, WishlistService } = Fashion;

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
  Fashion.tabs.onmessage = ({ data }) => {
    if ('cart' in data) CartService.setCount(data.cart, false);
    if ('wishlist' in data) WishlistService.setIds(data.wishlist, false);
  };
  // "Geri" düyməsi yaddaşdakı köhnə səhifəni göstərməsin
  window.addEventListener('pageshow', (event) => { if (event.persisted) location.reload(); });

  // ----- İstək düymələri (kartlar və məhsul səhifəsi) -----
  /** Serverdən gələn kartlarda seçilmiş məhsulları işarələyir. */
  components.syncWishlist = () => document.querySelectorAll('[data-wishlist-toggle]').forEach((button) => {
    button.setAttribute('aria-pressed', String(WishlistService.has(Number(button.dataset.wishlistToggle))));
  });
  document.addEventListener('wishlist:changed', components.syncWishlist);
  components.syncWishlist();
  document.addEventListener('click', async (event) => {
    const button = event.target.closest('[data-wishlist-toggle]');
    if (!button || button.dataset.busy) return;
    button.dataset.busy = 'true';
    const id = Number(button.dataset.wishlistToggle);
    try {
      const { added, message } = await WishlistService.toggle(id);
      if (message) components.toast(message);
      else if (added) components.toast('İstək siyahısına əlavə olundu.', { href: config.routes.wishlist, text: 'Siyahıya bax' });
      else components.toast('İstək siyahısından silindi.');
    } catch (error) {
      components.toast(Fashion.errorText(error, 'Siyahı yenilənmədi. Səhifəni yeniləyib təkrar cəhd edin.'));
    } finally {
      delete button.dataset.busy;
    }
  });

  // ----- Canlı axtarış -----
  const searchInput = document.querySelector('#searchDialog input');
  const searchResults = document.getElementById('searchResults');
  let lastSearch = 0;
  searchInput.addEventListener('input', utils.debounce(async () => {
    const search = ++lastSearch;
    const q = searchInput.value.trim();
    let html = '';
    let message = '';
    if (q.length > 1) {
      try {
        html = await Fashion.request(`${searchResults.dataset.url}?q=${encodeURIComponent(q)}`);
      } catch (error) {
        message = Fashion.errorText(error, ''); // başqa xətada Enter düyməsi mağaza səhifəsini açır
      }
    }
    if (search !== lastSearch) return; // daha yeni axtarış var
    searchResults.innerHTML = html;
    if (message) searchResults.textContent = message;
    components.syncWishlist();
  }, 250));

  // ----- Newsletter -----
  Fashion.forms.bind(document.getElementById('newsletterForm'), { Email: 'email' }, async (data, form) => {
    const button = form.querySelector('[type="submit"]');
    const status = form.querySelector('.form-status');
    button.disabled = true;
    try {
      const { succeeded, message } = JSON.parse(await Fashion.send(config.routes.newsletter, data));
      if (succeeded) form.reset();
      status.textContent = message;
    } catch (error) {
      status.textContent = Fashion.errorText(error, 'Abunəlik qeydə alınmadı. Bir dəqiqə sonra təkrar cəhd edin.');
    } finally {
      button.disabled = false;
    }
  });
});

// Yüklənməyən şəkil əvəzinə neytral placeholder
function replaceBrokenImage(image) {
  if (image.dataset.failed) return;
  image.dataset.failed = 'true';
  image.removeAttribute('srcset');
  image.src = `${Fashion.config.assetRoot}images/placeholder.svg`;
}
document.addEventListener('error', ({ target }) => {
  if (target instanceof HTMLImageElement) replaceBrokenImage(target);
}, true);
// Bu skriptdən əvvəl xəta vermiş şəkillər
document.querySelectorAll('img').forEach((image) => {
  if (image.complete && image.currentSrc && !image.naturalWidth) replaceBrokenImage(image);
});
