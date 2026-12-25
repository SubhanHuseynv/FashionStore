/* Ümumi konfiqurasiya: marşrutlar, lüğətlər, biznes sabitləri.
   MVC-yə keçəndə yalnız `routes` dəyişir (məs. '/Shop/Index'). */
window.Fashion = window.Fashion || {};

Fashion.config = {
  currency: 'AZN',
  pageSize: 12,
  maxQuantity: 10,
  freeShippingFrom: 100,
  assetRoot: '../../wwwroot/',
  routes: {
    home: '../Home/Index.html',
    shop: '../Shop/Index.html',
    product: '../Product/Details.html',
    cart: '../Cart/Index.html',
    checkout: '../Checkout/Index.html',
    checkoutSuccess: '../Checkout/Success.html',
    wishlist: '../Account/Wishlist.html'
  },
  storageKeys: {
    cart: 'fs.cart',
    wishlist: 'fs.wishlist',
    lastOrder: 'fs.lastOrder',
    newsletter: 'fs.newsletter'
  }
};

Fashion.genders = { men: 'Kişi', women: 'Qadın' };

Fashion.categories = {
  'dresses':  { name: 'Donlar', genders: ['women'] },
  'tops':     { name: 'Toplar və trikotaj', genders: ['women'] },
  't-shirts': { name: 'T-shirtlər', genders: ['men'] },
  'shirts':   { name: 'Köynəklər', genders: ['men', 'women'] },
  'trousers': { name: 'Şalvarlar', genders: ['men', 'women'] },
  'jeans':    { name: 'Cinslər', genders: ['men', 'women'] },
  'jackets':  { name: 'Gödəkçə və paltolar', genders: ['men', 'women'] },
  'hoodies':  { name: 'Hudilər', genders: ['men'] }
};

Fashion.colors = {
  black: { name: 'Qara', hex: '#161616' },
  white: { name: 'Ağ', hex: '#ffffff' },
  cream: { name: 'Krem', hex: '#ece4d4' },
  beige: { name: 'Bej', hex: '#cdb99c' },
  camel: { name: 'Dəvətükü', hex: '#b07d4b' },
  grey:  { name: 'Boz', hex: '#8f8f8d' },
  navy:  { name: 'Tünd göy', hex: '#222b40' },
  blue:  { name: 'Mavi', hex: '#7f9dbd' },
  green: { name: 'Yaşıl', hex: '#4a5548' },
  rose:  { name: 'Pudra', hex: '#c9aaa1' }
};

Fashion.sizeOrder = ['XS', 'S', 'M', 'L', 'XL', 'XXL', '26', '28', '30', '32', '34', '36'];

/* Çatdırılma üsulları. `cities: null` bütün şəhərlər deməkdir. */
Fashion.deliveryMethods = [
  { id: 'baku', name: 'Kuryer, Bakı', note: '1–2 iş günü', price: 5, cities: ['Bakı', 'Sumqayıt', 'Xırdalan'] },
  { id: 'regions', name: 'Poçt, regionlar', note: '3–5 iş günü', price: 7, cities: null }
];

Fashion.cities = ['Bakı', 'Sumqayıt', 'Xırdalan', 'Gəncə', 'Mingəçevir', 'Şirvan', 'Naxçıvan', 'Lənkəran', 'Şəki',
  'Yevlax', 'Xankəndi', 'Şuşa', 'Quba', 'Qusar', 'Xaçmaz', 'Qəbələ', 'İsmayıllı', 'Şamaxı', 'Zaqatala', 'Balakən',
  'Bərdə', 'Ağdam', 'Füzuli', 'Göyçay', 'Kürdəmir', 'Sabirabad', 'Salyan', 'Masallı', 'Astara', 'Tovuz', 'Qazax', 'Şəmkir'];
