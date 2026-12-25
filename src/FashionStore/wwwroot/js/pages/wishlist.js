/* Siyahıdan (və ya başqa tabda) silinən kartı səhifədən götürür. */
document.addEventListener('DOMContentLoaded', () => {
  const grid = document.getElementById('wishlistGrid');
  document.addEventListener('wishlist:changed', () => {
    grid.querySelectorAll('[data-product-id]').forEach((card) => {
      if (!Fashion.WishlistService.has(Number(card.dataset.productId))) card.remove();
    });
    grid.hidden = !grid.children.length;
    document.getElementById('wishlistEmpty').hidden = !grid.hidden;
  });
});
