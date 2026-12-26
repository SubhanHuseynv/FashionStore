/* Məhsul səhifəsi: qalereya sayğacı, variant seçimi, miqdar, səbət. Stok son olaraq serverdə yoxlanılır. */
document.addEventListener('DOMContentLoaded', () => {
  const { CartService, WishlistService, components, config } = Fashion;
  const el = (id) => document.getElementById(id);
  const productId = Number(el('productView').dataset.productId);
  const variants = JSON.parse(el('productView').dataset.variants);

  // ----- Şəkillər -----
  const track = el('galleryTrack');
  const updateCounter = () => {
    el('galleryCounter').textContent = `${Math.round(track.scrollLeft / track.clientWidth) + 1} / ${track.children.length}`;
  };
  track.addEventListener('scroll', updateCounter, { passive: true });
  updateCounter();

  // ----- Rəng, ölçü, miqdar -----
  const form = el('productForm');
  const value = (name) => form.querySelector(`[name="${name}"]:checked`)?.value;
  const find = (color, size) => variants.find((v) => v.color === color && v.size === size);
  let quantity = 1;

  function render() {
    const color = form.querySelector('[name="Color"]:checked');
    el('colorName').textContent = color ? color.getAttribute('aria-label') : '';
    form.querySelectorAll('[name="Size"]').forEach((input) => {
      input.disabled = !(find(color?.value, input.value)?.stock > 0);
      if (input.disabled) input.checked = false;
    });
    const variant = find(color?.value, value('Size'));
    const max = Math.min(config.maxQuantity, variant ? variant.stock : config.maxQuantity);
    quantity = Math.min(Math.max(1, quantity), max);
    el('quantityValue').textContent = quantity;
    el('quantityMinus').disabled = quantity === 1;
    el('quantityPlus').disabled = quantity === max;
    el('stockNote').textContent = variant && variant.stock <= config.lowStock ? `Bu ölçüdən ${variant.stock} ədəd qalıb.` : '';
    if (variant) el('sizeError').textContent = '';
    return variant;
  }
  form.addEventListener('change', render);
  el('quantityMinus').addEventListener('click', () => { quantity--; render(); });
  el('quantityPlus').addEventListener('click', () => { quantity++; render(); });
  render();

  // ----- Səbət və istək siyahısı -----
  const submit = form.querySelector('[type="submit"]');
  form.addEventListener('submit', async (event) => {
    event.preventDefault();
    const variant = render();
    if (!variant) {
      el('sizeError').textContent = 'Əvvəlcə ölçü seçin.';
      form.querySelector('[name="Size"]:not(:disabled)')?.focus();
      return;
    }
    submit.disabled = true;
    try {
      const { succeeded, message } = await CartService.add(variant.id, quantity);
      components.toast(message || 'Səbətə əlavə olundu.', succeeded || CartService.count() ? { href: config.routes.cart, text: 'Səbətə bax' } : null);
    } catch (error) {
      components.toast(Fashion.errorText(error, 'Səbətə əlavə olunmadı. Səhifəni yeniləyib təkrar cəhd edin.'));
    } finally {
      submit.disabled = false;
    }
  });

  // ----- Rəy: yalnız qiymət məcburidir, qalan qaydalar serverdədir -----
  const review = el('reviewForm');
  review?.addEventListener('change', () => { review.querySelector('[data-error-for="Rating"]').textContent = ''; });
  review?.addEventListener('submit', (event) => {
    if (review.elements.Rating.value) {
      review.querySelector('[type="submit"]').disabled = true;
      return;
    }
    event.preventDefault();
    review.querySelector('[data-error-for="Rating"]').textContent = 'Qiyməti seçin.';
    review.elements.Rating[0].focus();
  });

  const wish = el('wishlistButton');
  const renderWish = () => {
    wish.textContent = WishlistService.has(productId) ? 'İstək siyahısındadır, sil' : 'İstək siyahısına əlavə et';
  };
  document.addEventListener('wishlist:changed', renderWish);
  renderWish();
});
