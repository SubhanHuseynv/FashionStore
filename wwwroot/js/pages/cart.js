document.addEventListener('DOMContentLoaded', () => {
  const { CartService, components, colors, config, utils } = Fashion;
  const view = document.getElementById('cartView');
  const list = document.getElementById('cartLines');
  const empty = document.getElementById('cartEmpty');

  const lineHtml = (line) => {
    const { product } = line;
    const name = utils.escape(product.name);
    const url = utils.productUrl(product.id);
    return `
    <article class="cart-line" data-key="${utils.escape(line.key)}">
      <a href="${url}" tabindex="-1" aria-hidden="true">${utils.imageTag(product.images[0], '', '160px')}</a>
      <div>
        <h2><a href="${url}">${name}</a></h2>
        <p class="cart-line__meta">${colors[line.color].name}, ölçü ${utils.escape(line.size)}<br>${utils.price(product.price)}</p>
        <div class="cart-line__actions">
          <div class="quantity" role="group" aria-label="Miqdar: ${name}">
            <button type="button" data-step="-1" aria-label="Azalt"${line.quantity === 1 ? ' disabled' : ''}>−</button>
            <output>${line.quantity}</output>
            <button type="button" data-step="1" aria-label="Artır"${line.quantity === config.maxQuantity ? ' disabled' : ''}>+</button>
          </div>
          <button class="link-btn" type="button" data-remove aria-label="Səbətdən sil: ${name}">Sil</button>
        </div>
      </div>
      <p class="cart-line__total">${utils.price(line.lineTotal)}</p>
    </article>`;
  };

  async function render() {
    const { items, subtotal, total } = await CartService.getDetails();
    view.hidden = !items.length;
    empty.hidden = Boolean(items.length);
    list.innerHTML = items.map(lineHtml).join('');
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
    const { key } = row.dataset;
    if ('remove' in button.dataset) {
      CartService.remove(key);
      components.toast('Məhsul səbətdən silindi.');
      return;
    }
    const { step } = button.dataset;
    CartService.setQuantity(key, Number(row.querySelector('output').textContent) + Number(step));
    requestAnimationFrame(() => {
      const fresh = list.querySelector(`[data-key="${CSS.escape(key)}"] [data-step="${step}"]`);
      (fresh?.disabled ? fresh.parentElement.querySelector('button:not(:disabled)') : fresh)?.focus();
    });
  });

  document.addEventListener('cart:changed', render);
  render();
});
