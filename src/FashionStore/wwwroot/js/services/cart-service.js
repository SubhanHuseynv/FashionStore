/* Səbət. localStorage-də yalnız {productId, size, color, quantity} saxlanır,
   qiymət həmişə kataloqdan oxunur. Dəyişiklikdə `cart:changed` hadisəsi göndərilir. */
Fashion.CartService = (function () {
  const KEY = Fashion.config.storageKeys.cart;
  const read = () => Fashion.storage.read(KEY, []);
  const lineKey = (l) => `${l.productId}|${l.size}|${l.color}`;
  const clamp = (n) => Math.min(Math.max(1, Math.floor(n) || 1), Fashion.config.maxQuantity);

  function save(lines) {
    Fashion.storage.write(KEY, lines);
    document.dispatchEvent(new CustomEvent('cart:changed'));
  }

  return {
    add(productId, size, color, quantity = 1) {
      const lines = read();
      const item = { productId, size, color, quantity: clamp(quantity) };
      const existing = lines.find((l) => lineKey(l) === lineKey(item));
      if (existing) existing.quantity = clamp(existing.quantity + item.quantity);
      else lines.push(item);
      save(lines);
    },

    setQuantity(key, quantity) {
      save(read().map((l) => (lineKey(l) === key ? { ...l, quantity: clamp(quantity) } : l)));
    },

    remove(key) {
      save(read().filter((l) => lineKey(l) !== key));
    },

    clear() { save([]); },

    count() { return read().reduce((sum, l) => sum + l.quantity, 0); },

    /** Məhsul məlumatı ilə birləşdirilmiş sətirlər və yekunlar. */
    async getDetails(deliveryPrice = 0) {
      const lines = read();
      const products = await Fashion.ProductService.getByIds(lines.map((l) => l.productId));
      const items = lines.flatMap((line) => {
        const product = products.find((p) => p.id === line.productId);
        return product ? [{ ...line, key: lineKey(line), product, lineTotal: product.price * line.quantity }] : [];
      });
      const subtotal = items.reduce((sum, i) => sum + i.lineTotal, 0);
      const shipping = subtotal === 0 || subtotal >= Fashion.config.freeShippingFrom ? 0 : deliveryPrice;
      return { items, subtotal, shipping, total: subtotal + shipping };
    }
  };
})();
