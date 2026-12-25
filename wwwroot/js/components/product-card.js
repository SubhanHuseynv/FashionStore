/* Məhsul kartı (gələcək _ProductCard.cshtml partial-ı) və istək düyməsi. */
Fashion.components = Fashion.components || {};

Fashion.components.priceHtml = function (product) {
  const { price } = Fashion.utils;
  return product.oldPrice
    ? `<span class="price"><span class="visually-hidden">Endirimli qiymət:</span> <span class="price__now price__now--sale">${price(product.price)}</span>
       <span class="visually-hidden">Əvvəlki qiymət:</span> <s class="price__old">${price(product.oldPrice)}</s></span>`
    : `<span class="price"><span class="price__now">${price(product.price)}</span></span>`;
};

Fashion.components.productCard = function (product) {
  const { escape, imageTag, productUrl } = Fashion.utils;
  const sizes = '(min-width: 1000px) 25vw, (min-width: 700px) 33vw, 50vw';
  const wished = Fashion.WishlistService.has(product.id);
  const badge = product.oldPrice
    ? `<span class="card__badge card__badge--sale">−${Math.round((1 - product.price / product.oldPrice) * 100)}%</span>`
    : product.isNew ? '<span class="card__badge">Yeni</span>' : '';

  return `
  <article class="card" data-product-id="${product.id}">
    <div class="card__media">
      ${imageTag(product.images[0], '', sizes)}
      ${product.images[1] ? imageTag(product.images[1], '', sizes, { className: 'card__alt' }) : ''}
      ${badge}
    </div>
    <button class="icon-btn card__wish" type="button" data-wishlist-toggle="${product.id}" aria-pressed="${wished}"
      aria-label="İstək siyahısı: ${escape(product.name)}">
      <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M12 20.5S3.5 15.5 3.5 9.3A4.7 4.7 0 0 1 12 6.7a4.7 4.7 0 0 1 8.5 2.6c0 6.2-8.5 11.2-8.5 11.2z"/></svg>
    </button>
    <div class="card__body">
      <h3 class="card__name"><a href="${productUrl(product.id)}">${escape(product.name)}</a></h3>
      ${Fashion.components.priceHtml(product)}
      <ul class="card__colors" aria-label="Rənglər">
        ${product.availableColors.map((c) => `<li style="--swatch:${Fashion.colors[c].hex}" title="${Fashion.colors[c].name}"><span class="visually-hidden">${Fashion.colors[c].name}</span></li>`).join('')}
      </ul>
    </div>
  </article>`;
};

/** Konteynerə məhsul siyahısı yazır. */
Fashion.components.renderProducts = function (container, products) {
  if (container) container.innerHTML = products.map(Fashion.components.productCard).join('');
};

Fashion.components.emptyState = function (title, text, linkText = 'Mağazaya keç', href = Fashion.config.routes.shop) {
  return `<div class="empty"><h2>${title}</h2><p>${text}</p><a class="btn" href="${href}">${linkText}</a></div>`;
};
