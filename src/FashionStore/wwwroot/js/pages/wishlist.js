document.addEventListener('DOMContentLoaded', () => {
  const { WishlistService, components, config } = Fashion;
  const grid = document.getElementById('wishlistGrid');
  const empty = document.getElementById('wishlistEmpty');

  async function render() {
    const ids = WishlistService.ids();
    let html = '';
    if (ids.length) {
      try {
        const response = await fetch(`${config.routes.wishlistItems}?${ids.map((id) => `id=${id}`).join('&')}`);
        if (!response.ok) throw new Error(response.status);
        html = await response.text(); // serverin hazırladığı kartlar
      } catch {
        components.toast('Siyahı yüklənmədi. Səhifəni yeniləyin.');
        return;
      }
    }
    grid.innerHTML = html;
    grid.hidden = !grid.children.length;
    empty.hidden = !grid.hidden;
    components.syncWishlist();
  }
  document.addEventListener('wishlist:changed', render);
  render();
});
