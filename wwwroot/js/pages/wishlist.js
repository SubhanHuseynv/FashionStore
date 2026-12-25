document.addEventListener('DOMContentLoaded', () => {
  const { WishlistService, ProductService, components } = Fashion;
  const grid = document.getElementById('wishlistGrid');
  const empty = document.getElementById('wishlistEmpty');

  async function render() {
    const products = await ProductService.getByIds(WishlistService.ids());
    components.renderProducts(grid, products);
    grid.hidden = !products.length;
    empty.hidden = Boolean(products.length);
  }
  document.addEventListener('wishlist:changed', render);
  render();
});
