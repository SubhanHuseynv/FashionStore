document.addEventListener('DOMContentLoaded', () => {
  const { CartService, components, cities, config, deliveryMethods, forms, storage, utils } = Fashion;
  const el = (id) => document.getElementById(id);
  const form = el('checkoutForm');
  const { City: city } = form.elements;

  city.insertAdjacentHTML('beforeend', cities.map((c) => `<option>${c}</option>`).join(''));

  // Şəhərə uyğun çatdırılma üsulu: Bakı və ətrafı kuryer, qalanları poçt
  const methodFor = (name) => deliveryMethods.find((m) => !m.cities || m.cities.includes(name));
  let method = deliveryMethods[0];

  async function render() {
    let cart;
    try {
      cart = await CartService.getDetails(method.price);
    } catch {
      components.toast('Səbət yüklənmədi. Səhifəni yeniləyin.');
      return;
    }
    const { items, subtotal, shipping, total } = cart;
    form.hidden = !items.length;
    el('checkoutEmpty').hidden = Boolean(items.length);

    el('deliveryOptions').innerHTML = deliveryMethods.map((m) => `
      <label class="radio-card">
        <input type="radio" name="DeliveryMethod" value="${m.id}"${m === method ? ' checked' : ' disabled'}>
        <span>${m.name}<small>${m.note}</small></span>
        <span>${subtotal >= config.freeShippingFrom ? 'Pulsuz' : utils.price(m.price)}</span>
      </label>`).join('');

    el('orderLines').innerHTML = items.map((line) => `
      <div class="mini-line">
        ${utils.thumbnail(line.image)}
        <span>${utils.escape(line.name)}<small>${utils.escape(line.color)}, ölçü ${utils.escape(line.size)}, ${line.quantity} ədəd</small></span>
        <span>${utils.price(line.lineTotal)}</span>
      </div>`).join('');
    el('subtotal').textContent = utils.price(subtotal);
    el('shippingCost').textContent = shipping ? utils.price(shipping) : 'Pulsuz';
    el('total').textContent = utils.price(total);
  }

  city.addEventListener('change', () => { method = methodFor(city.value); render(); });
  forms.bindPhoneMask(form.elements.PhoneNumber);
  forms.bind(form, {
    FirstName: 'name', LastName: 'name', PhoneNumber: 'phone', City: 'required', Address: 'address'
  }, async (data) => {
    // Backend-də: POST /Checkout. Demo rejimində şəxsi məlumatlar yadda saxlanmır.
    const { items, total, changed } = await CartService.getDetails(method.price);
    if (!items.length || changed) return; // dəyişən məbləği alıcı əvvəlcə görməlidir
    storage.write(config.storageKeys.lastOrder, {
      number: `N-${String(Date.now()).slice(-6)}`,
      firstName: data.FirstName.trim(),
      city: data.City,
      delivery: `${method.name}, ${method.note}`,
      itemCount: items.reduce((sum, i) => sum + i.quantity, 0),
      total
    });
    CartService.clear();
    location.href = config.routes.checkoutSuccess;
  });

  document.addEventListener('cart:changed', render);
  render();
});
