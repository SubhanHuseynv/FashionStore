/* Səbət. localStorage-də yalnız {variantId, quantity} saxlanır; ad, qiymət və stok hər dəfə serverdən oxunur.
   Dəyişiklikdə `cart:changed` hadisəsi göndərilir. */
Fashion.CartService = (function () {
  const { config, storage } = Fashion;
  const KEY = config.storageKeys.cart;
  const read = () => storage.read(KEY, []);
  const clamp = (n, stock = config.maxQuantity) => Math.min(Math.max(1, Math.floor(n) || 1), config.maxQuantity, stock);

  function save(lines) {
    storage.write(KEY, lines);
    document.dispatchEvent(new CustomEvent('cart:changed'));
  }

  return {
    add(variantId, quantity, stock) {
      const lines = read();
      const existing = lines.find((l) => l.variantId === variantId);
      if (existing) existing.quantity = clamp(existing.quantity + quantity, stock);
      else lines.push({ variantId, quantity: clamp(quantity, stock) });
      save(lines);
    },

    setQuantity(variantId, quantity) {
      save(read().map((l) => (l.variantId === variantId ? { ...l, quantity: clamp(quantity) } : l)));
    },

    remove(variantId) {
      save(read().filter((l) => l.variantId !== variantId));
    },

    clear() { save([]); },

    count() { return read().reduce((sum, l) => sum + l.quantity, 0); },

    /** Sətirlər və yekunlar. Satışdan çıxan sətir silinir, miqdar stoka endirilir (`changed`). Server cavab vermirsə xəta atır. */
    async getDetails(deliveryPrice = 0) {
      const ids = read().slice(0, 200).map((l) => l.variantId); // serverin bir sorğuda qəbul etdiyi say
      let variants = [];
      if (ids.length) {
        const response = await fetch(`${config.routes.cartVariants}?${ids.map((id) => `id=${id}`).join('&')}`);
        if (!response.ok) throw new Error(response.status);
        variants = await response.json();
      }
      const lines = read(); // sorğu gedərkən səbət dəyişə bilər
      const items = lines.flatMap((line) => {
        const variant = variants.find((v) => v.variantId === line.variantId);
        if (!variant) return ids.includes(line.variantId) ? [] : [line];
        const quantity = clamp(line.quantity, variant.stock);
        return [{ ...variant, quantity, lineTotal: variant.price * quantity }];
      });
      const changed = items.length !== lines.length || items.some((item, i) => item.quantity !== lines[i].quantity);
      if (changed) save(items.map(({ variantId, quantity }) => ({ variantId, quantity })));

      const known = items.filter((item) => item.name);
      const subtotal = known.reduce((sum, i) => sum + i.lineTotal, 0);
      const shipping = subtotal === 0 || subtotal >= config.freeShippingFrom ? 0 : deliveryPrice;
      return { items: known, subtotal, shipping, total: subtotal + shipping, changed };
    }
  };
})();
