/* Ümumi konfiqurasiya: marşrutlar, biznes sabitləri.
   Ünvanlar Controllers/ qovluğundakı [Route] dəyərləri ilə eynidir. */
window.Fashion = window.Fashion || {};

Fashion.config = {
  currency: 'AZN',
  maxQuantity: 10,
  lowStock: 5,
  freeShippingFrom: 100,
  assetRoot: '/',
  routes: {
    home: '/',
    shop: '/magaza',
    cart: '/sebet',
    cartVariants: '/sebet/variantlar',
    checkout: '/sifaris',
    checkoutSuccess: '/sifaris/tamamlandi',
    wishlist: '/istek-siyahisi',
    wishlistItems: '/istek-siyahisi/mehsullar'
  },
  storageKeys: {
    cart: 'fs.cart.v2',
    wishlist: 'fs.wishlist.v2',
    lastOrder: 'fs.lastOrder',
    newsletter: 'fs.newsletter'
  }
};

/* Çatdırılma üsulları. `cities: null` bütün şəhərlər deməkdir. */
Fashion.deliveryMethods = [
  { id: 'baku', name: 'Kuryer, Bakı', note: '1–2 iş günü', price: 5, cities: ['Bakı', 'Sumqayıt', 'Xırdalan'] },
  { id: 'regions', name: 'Poçt, regionlar', note: '3–5 iş günü', price: 7, cities: null }
];

Fashion.cities = ['Bakı', 'Sumqayıt', 'Xırdalan', 'Gəncə', 'Mingəçevir', 'Şirvan', 'Naxçıvan', 'Lənkəran', 'Şəki',
  'Yevlax', 'Xankəndi', 'Şuşa', 'Quba', 'Qusar', 'Xaçmaz', 'Qəbələ', 'İsmayıllı', 'Şamaxı', 'Zaqatala', 'Balakən',
  'Bərdə', 'Ağdam', 'Füzuli', 'Göyçay', 'Kürdəmir', 'Sabirabad', 'Salyan', 'Masallı', 'Astara', 'Tovuz', 'Qazax', 'Şəmkir'];
