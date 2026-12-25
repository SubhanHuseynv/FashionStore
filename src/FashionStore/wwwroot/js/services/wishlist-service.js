/* İstək siyahısı serverdədir; səhifə açılanda məhsul id-ləri header elementində gəlir. */
Fashion.WishlistService = (function () {
  let ids = JSON.parse(document.getElementById('siteHeader').dataset.wishlist);

  function setIds(value, broadcast = true) {
    ids = value;
    document.dispatchEvent(new CustomEvent('wishlist:changed'));
    if (broadcast) Fashion.tabs.postMessage({ wishlist: value });
  }

  return {
    has: (id) => ids.includes(id),
    count: () => ids.length,
    setIds,

    /** Əlavə edir və ya silir: { added, message }. */
    async toggle(id) {
      const added = !ids.includes(id);
      const result = await (await Fashion.post(Fashion.config.routes.wishlist, { productId: id, added })).json();
      setIds(result.ids);
      return { added, message: result.message };
    }
  };
})();
