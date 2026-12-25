document.addEventListener('DOMContentLoaded', () => {
  const { CartService, components, config, utils } = Fashion;
  const view = document.getElementById('cartView');
  const list = document.getElementById('cartLines');
  const empty = document.getElementById('cartEmpty');
  let lastRender = 0;
  let focusAfterRender = null;

  const lineHtml = (line) => {
    const name = utils.escape(line.name);
    const url = `/mehsul/${encodeURIComponent(line.slug)}`;
    return `
    <article class="cart-line" data-variant="${line.variantId}">
      <a href="${url}" tabindex="-1" aria-hidden="true">${utils.thumbnail(line.image)}</a>
      <div>
        <h2><a href="${url}">${name}</a></h2>
        <p class="cart-line__meta">${utils.escape(line.color)}, ölçü ${utils.escape(line.size)}<br>${utils.price(line.price)}</p>
        <div class="cart-line__actions">
          <div class="quantity" role="group" aria-label="Miqdar: ${name}">
            <button type="button" data-step="-1" aria-label="Azalt"${line.quantity === 1 ? ' disabled' : ''}>−</button>
            <output>${line.quantity}</output>
            <button type="button" data-step="1" aria-label="Artır"${line.quantity >= Math.min(config.maxQuantity, line.stock) ? ' disabled' : ''}>+</button>
          </div>
          <button class="link-btn" type="button" data-remove aria-label="Səbətdən sil: ${name}">Sil</button>
        </div>
      </div>
      <p class="cart-line__total">${utils.price(line.lineTotal)}</p>
    </article>`;
  };

  async function render() {
    const current = ++lastRender;
    let cart;
    try {
      cart = await CartService.getDetails();
    } catch {
      components.toast('Səbət yüklənmədi. Səhifəni yeniləyin.');
      return;
    }
    if (cart.changed) components.toast('Səbət yeniləndi: bəzi məhsullar stokda azalıb və ya bitib.');
    if (current !== lastRender) return; // daha yeni vəziyyət çəkilir
    const { items, subtotal, total } = cart;
    view.hidden = !items.length;
    empty.hidden = Boolean(items.length);
    list.innerHTML = items.map(lineHtml).join('');
    if (focusAfterRender) {
      const button = list.querySelector(focusAfterRender);
      (button?.disabled ? button.parentElement.querySelector('button:not(:disabled)') : button)?.focus();
      focusAfterRender = null;
    }
    document.getElementById('subtotal').textContent = utils.price(subtotal);
    document.getElementById('total').textContent = utils.price(total);

    const left = config.freeShippingFrom - subtotal;
    document.getElementById('shippingCost').textContent = left > 0 ? 'Növbəti addımda' : 'Pulsuz';
    document.getElementById('shippingNote').textContent = left > 0
      ? `Pulsuz çatdırılma üçün ${utils.price(left)} qalıb.`
      : 'Çatdırılma pulsuzdur.';
  }

  list.addEventListener('click', (event) => {
    const button = event.target.closest('button');
    if (!button) return;
    const row = button.closest('.cart-line');
    const variantId = Number(row.dataset.variant);
    if ('remove' in button.dataset) {
      CartService.remove(variantId);
      components.toast('Məhsul səbətdən silindi.');
      return;
    }
    const { step } = button.dataset;
    CartService.setQuantity(variantId, Number(row.querySelector('output').textContent) + Number(step));
    focusAfterRender = `[data-variant="${variantId}"] [data-step="${step}"]`;
  });

  document.addEventListener('cart:changed', render);
  render();
});
