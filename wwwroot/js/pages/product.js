document.addEventListener('DOMContentLoaded', async () => {
  const { ProductService, CartService, WishlistService, components, categories, colors, genders, config, utils } = Fashion;
  const el = (id) => document.getElementById(id);

  const product = await ProductService.getById(new URLSearchParams(location.search).get('id'));
  if (!product) {
    el('productView').innerHTML = components.emptyState('Məhsul tapılmadı', 'Bu məhsul satışdan çıxarılıb və ya keçid səhvdir.');
    el('relatedSection').hidden = true;
    return;
  }

  // ----- Məlumat -----
  document.title = `${product.name} | NARIN`;
  const category = categories[product.category];
  const shopUrl = `${config.routes.shop}?gender=${product.gender}`;
  el('crumbGender').textContent = genders[product.gender];
  el('crumbGender').href = shopUrl;
  el('crumbCategory').textContent = category.name;
  el('crumbCategory').href = `${shopUrl}&category=${product.category}`;
  el('productName').textContent = product.name;
  el('productPrice').innerHTML = components.priceHtml(product);
  el('productDescription').textContent = product.description;

  // ----- Şəkillər -----
  const track = el('galleryTrack');
  track.innerHTML = product.images
    .map((src, i) => utils.imageTag(src, `${product.name}, şəkil ${i + 1}`, '(min-width: 900px) 32vw, 100vw', { lazy: i > 0 })).join('');
  const counter = el('galleryCounter');
  const updateCounter = () => { counter.textContent = `${Math.round(track.scrollLeft / track.clientWidth) + 1} / ${product.images.length}`; };
  track.addEventListener('scroll', updateCounter, { passive: true });
  updateCounter();

  // ----- Seçimlər -----
  const form = el('productForm');
  el('colorOptions').innerHTML = product.availableColors.map((c, i) => `
    <label class="color-option" title="${colors[c].name}">
      <input type="radio" name="Color" value="${c}" aria-label="${colors[c].name}"${i === 0 ? ' checked' : ''}>
      <span style="--swatch:${colors[c].hex}"></span>
    </label>`).join('');
  el('sizeOptions').innerHTML = product.availableSizes.map((s) => `
    <label class="size-option"><input type="radio" name="Size" value="${s}"><span>${s}</span></label>`).join('');

  const updateLabels = () => {
    el('colorName').textContent = colors[form.elements.Color.value].name;
    if (form.elements.Size.value) el('sizeError').textContent = '';
  };
  form.addEventListener('change', updateLabels);
  updateLabels();

  // ----- Miqdar -----
  let quantity = 1;
  const setQuantity = (value) => {
    quantity = Math.min(Math.max(1, value), config.maxQuantity);
    el('quantityValue').textContent = quantity;
    el('quantityMinus').disabled = quantity === 1;
    el('quantityPlus').disabled = quantity === config.maxQuantity;
  };
  el('quantityMinus').addEventListener('click', () => setQuantity(quantity - 1));
  el('quantityPlus').addEventListener('click', () => setQuantity(quantity + 1));
  setQuantity(1);

  // ----- Səbət və istək siyahısı -----
  form.addEventListener('submit', (event) => {
    event.preventDefault();
    const size = form.elements.Size.value;
    if (!size) {
      el('sizeError').textContent = 'Əvvəlcə ölçü seçin.';
      form.querySelector('[name="Size"]').focus();
      return;
    }
    CartService.add(product.id, size, form.elements.Color.value, quantity);
    components.toast('Səbətə əlavə olundu.', { href: config.routes.cart, text: 'Səbətə bax' });
  });

  const wish = el('wishlistButton');
  wish.dataset.wishlistToggle = product.id;
  const renderWish = () => {
    const added = WishlistService.has(product.id);
    wish.setAttribute('aria-pressed', String(added));
    wish.textContent = added ? 'İstək siyahısındadır, sil' : 'İstək siyahısına əlavə et';
  };
  document.addEventListener('wishlist:changed', renderWish);
  renderWish();

  // ----- Ölçü cədvəli: bel ölçüsü və ya hərf ölçüsü -----
  const isWaist = /^\d+$/.test(product.availableSizes[0]);
  el('sizeTableLetter').hidden = isWaist;
  el('sizeTableWaist').hidden = !isWaist;

  components.renderProducts(el('relatedProducts'), await ProductService.getRelated(product, 4));
});
