/* Ümumi konfiqurasiya: marşrutlar, biznes sabitləri.
   Ünvanlar Controllers/ qovluğundakı [Route] dəyərləri ilə eynidir. */
window.Fashion = window.Fashion || {};

Fashion.config = {
  maxQuantity: 10,
  lowStock: 5,
  requestTimeout: 15000,
  assetRoot: '/',
  routes: {
    cart: '/sebet',
    cartAdd: '/sebet/elave',
    wishlist: '/istek-siyahisi',
    newsletter: '/bulleten'
  }
};
