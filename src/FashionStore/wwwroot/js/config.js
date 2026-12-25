/* Ümumi konfiqurasiya: marşrutlar, biznes sabitləri.
   Ünvanlar Controllers/ qovluğundakı [Route] dəyərləri ilə eynidir. */
window.Fashion = window.Fashion || {};

Fashion.config = {
  currency: 'AZN',
  maxQuantity: 10,
  lowStock: 5,
  assetRoot: '/',
  routes: {
    home: '/',
    shop: '/magaza',
    cart: '/sebet',
    cartAdd: '/sebet/elave',
    wishlist: '/istek-siyahisi'
  },
  storageKeys: {
    newsletter: 'fs.newsletter'
  }
};
