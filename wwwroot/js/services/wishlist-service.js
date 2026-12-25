/* İstək siyahısı: localStorage-də məhsul id-ləri. */
Fashion.WishlistService = (function () {
  const KEY = Fashion.config.storageKeys.wishlist;
  const read = () => Fashion.storage.read(KEY, []);

  return {
    ids: read,
    has: (id) => read().includes(id),
    count: () => read().length,

    /** Əlavə edir və ya silir; yeni vəziyyəti qaytarır. */
    toggle(id) {
      const ids = read();
      const added = !ids.includes(id);
      Fashion.storage.write(KEY, added ? [...ids, id] : ids.filter((x) => x !== id));
      document.dispatchEvent(new CustomEvent('wishlist:changed'));
      return added;
    }
  };
})();
