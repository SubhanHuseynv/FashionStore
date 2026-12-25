/* Mock məhsul kataloqu. Sahələr gələcək Product modeli ilə eynidir (Models/README.md);
   adlar ASP.NET Core JSON-un standart camelCase formatındadır.

   Mərhələ 8-də məhsullar serverdən gələcək və bu fayl silinəcək. */
(function () {
  const CDN = 'https://images.unsplash.com/photo-';

  // Bütöv kadr
  const full = (id) => `${CDN}${id}?auto=format&q=75&fit=crop`;
  // Eyni kadrdan yaxın plan: x, y fokus nöqtəsi (0–1), z yaxınlaşdırma
  const detail = (id, x, y, z) => `${full(id)}&crop=focalpoint&fp-x=${x}&fp-y=${y}&fp-z=${z}`;

  const TOP = ['XS', 'S', 'M', 'L', 'XL'];
  const MEN = ['S', 'M', 'L', 'XL', 'XXL'];
  const WAIST_M = ['28', '30', '32', '34', '36'];
  const WAIST_W = ['26', '28', '30', '32'];

  Fashion.products = [
    // ---------- Kişi: T-shirtlər ----------
    { id: 1, name: 'Sıx pambıqdan T-shirt', category: 't-shirts', gender: 'men', price: 39, oldPrice: null,
      description: 'Sıx toxunuşlu pambıqdan düz biçimli T-shirt. Yaxalığı formasını saxlayır, çiyin tikişi bir qədər aşağı salınıb.',
      images: [full('1592994238317-fcf75c5466fd'), detail('1592994238317-fcf75c5466fd', .5, .6, 1.7), detail('1592994238317-fcf75c5466fd', .5, .38, 2.2)],
      availableSizes: MEN, availableColors: ['white', 'black', 'grey'], isNew: false, isFeatured: true },
    { id: 2, name: 'Klassik qara T-shirt', category: 't-shirts', gender: 'men', price: 35, oldPrice: null,
      description: 'Gündəlik qarderobun əsası: yumşaq daranmış pambıq, dəyirmi yaxa, bədənə rahat oturan biçim.',
      images: [full('1793059669125-77e4afc786cb'), detail('1793059669125-77e4afc786cb', .5, .6, 1.6)],
      availableSizes: MEN, availableColors: ['black', 'white', 'navy'], isNew: false, isFeatured: false },
    { id: 3, name: 'Dar biçimli T-shirt', category: 't-shirts', gender: 'men', price: 29, oldPrice: 42,
      description: 'Elastan qatqılı pambıqdan bədənə oturan T-shirt. Pencəyin altından geyinmək üçün də uyğundur.',
      images: [full('1759346617233-9c57f44535fd'), full('1759346617240-b45ed956868e'), detail('1759346617233-9c57f44535fd', .5, .62, 1.7)],
      availableSizes: ['S', 'M', 'L', 'XL'], availableColors: ['grey', 'black'], isNew: false, isFeatured: false },

    // ---------- Kişi: Köynəklər ----------
    { id: 4, name: 'Mavi oksford köynək', category: 'shirts', gender: 'men', price: 79, oldPrice: null,
      description: 'Oksford toxunuşlu pambıqdan köynək. Qolu qatlayanda da səliqəli qalır, həm ofisə, həm həftəsonuna yaraşır.',
      images: [full('1624835567150-0c530a20d8cc'), detail('1624835567150-0c530a20d8cc', .5, .5, 1.7), detail('1624835567150-0c530a20d8cc', .52, .36, 2.2)],
      availableSizes: MEN, availableColors: ['blue', 'white'], isNew: false, isFeatured: true },
    { id: 5, name: 'Dik yaxalı kətan köynək', category: 'shirts', gender: 'men', price: 85, oldPrice: null,
      description: 'Yuyulmuş kətandan dik yaxalı köynək. İsti günlərdə nəfəs alır, hər yuyulduqca yumşalır.',
      images: [full('1627686011747-74adda3d2343'), detail('1627686011747-74adda3d2343', .5, .55, 1.6)],
      availableSizes: MEN, availableColors: ['white', 'cream', 'beige'], isNew: true, isFeatured: false },
    { id: 6, name: 'Zolaqlı pambıq köynək', category: 'shirts', gender: 'men', price: 69, oldPrice: 95,
      description: 'Şaquli zolaqlı, sərbəst biçimli köynək. Sinə cibi və bir qədər uzadılmış arxa ətəyi var.',
      images: [full('1791631064425-0e7e04aa9a95'), full('1791631064348-0337580f80d1'), full('1791631064142-244fa3bfab5c')],
      availableSizes: ['S', 'M', 'L', 'XL'], availableColors: ['beige'], isNew: false, isFeatured: false },
    { id: 7, name: 'Kətan üst köynək', category: 'shirts', gender: 'men', price: 98, oldPrice: null,
      description: 'T-shirtün üstündən geyinmək üçün nəzərdə tutulmuş qalın kətan köynək. Yüngül gödəkçəni əvəz edir.',
      images: [full('1668603145969-26173ef4e895'), detail('1668603145969-26173ef4e895', .5, .6, 1.6)],
      availableSizes: MEN, availableColors: ['cream', 'beige', 'green'], isNew: true, isFeatured: true },

    // ---------- Kişi: Şalvarlar ----------
    { id: 8, name: 'Büzməli geniş şalvar', category: 'trousers', gender: 'men', price: 95, oldPrice: null,
      description: 'Beldən büzməli, aşağıya doğru yüngülcə daralan şalvar. Yumşaq pambıq parça hərəkətdə yaxşı düşür.',
      images: [full('1744535814652-9cd3a3dea348'), detail('1744535814652-9cd3a3dea348', .5, .72, 1.8), detail('1744535814652-9cd3a3dea348', .5, .4, 1.8)],
      availableSizes: WAIST_M, availableColors: ['rose', 'beige', 'black'], isNew: true, isFeatured: true },
    { id: 9, name: 'Uzun paçalı xaki şalvar', category: 'trousers', gender: 'men', price: 89, oldPrice: null,
      description: 'Hündür belli, geniş paçalı şalvar. Kəmər üçün ilgəkləri və yan cibləri var.',
      images: [full('1756748373294-9440e717c78e'), detail('1756748373294-9440e717c78e', .66, .7, 1.8)],
      availableSizes: WAIST_M, availableColors: ['beige', 'green'], isNew: false, isFeatured: false },
    { id: 10, name: 'Tünd göy çinos', category: 'trousers', gender: 'men', price: 59, oldPrice: 82,
      description: 'Topuqda bitən dar biçimli çinos. Elastan qatqısı bütün gün rahatlıq verir.',
      images: [full('1584865288642-42078afe6942'), detail('1584865288642-42078afe6942', .5, .65, 1.7)],
      availableSizes: WAIST_M, availableColors: ['navy', 'beige', 'black'], isNew: false, isFeatured: false },

    // ---------- Kişi: Cinslər ----------
    { id: 11, name: 'Düz biçimli tünd cins', category: 'jeans', gender: 'men', price: 109, oldPrice: null,
      description: 'Sıx denimdən beş cibli, düz biçimli cins. Metal düymə və kontrast tikişlərlə tamamlanıb.',
      images: [full('1754555009601-498e9873197e'), full('1754555009599-9f0d848748e7'), detail('1754555009601-498e9873197e', .45, .35, 1.8)],
      availableSizes: WAIST_M, availableColors: ['navy'], isNew: true, isFeatured: false },
    { id: 12, name: 'Qara cins', category: 'jeans', gender: 'men', price: 99, oldPrice: null,
      description: 'Rəngini uzun müddət saxlayan qara denim. Düz paça, orta bel.',
      images: [full('1624378439575-d8705ad7ae80'), detail('1624378439575-d8705ad7ae80', .5, .2, 1.8)],
      availableSizes: WAIST_M, availableColors: ['black', 'grey'], isNew: false, isFeatured: false },
    { id: 13, name: 'Dar biçimli mavi cins', category: 'jeans', gender: 'men', price: 72, oldPrice: 104,
      description: 'Elastik denimdən dar biçimli cins. Topuqda qatlanaraq da geyinilə bilər.',
      images: [full('1620228922597-cca58f177310'), detail('1620228922597-cca58f177310', .48, .68, 2)],
      availableSizes: ['30', '32', '34', '36'], availableColors: ['blue', 'navy'], isNew: false, isFeatured: false },

    // ---------- Kişi: Gödəkçə və paltolar ----------
    { id: 14, name: 'İkisıra düyməli yun palto', category: 'jackets', gender: 'men', price: 289, oldPrice: null,
      description: 'Geniş yaxalı, ikisıra düyməli palto. Yun qarışığı istini saxlayır, biçimi isə qalın trikotaj üçün yer qoyur.',
      images: [full('1640537055983-0db477195e5d'), detail('1640537055983-0db477195e5d', .5, .6, 1.6), detail('1640537055983-0db477195e5d', .5, .4, 1.9)],
      availableSizes: MEN, availableColors: ['grey', 'black'], isNew: true, isFeatured: true },
    { id: 15, name: 'Dəvətükü rəngli palto', category: 'jackets', gender: 'men', price: 265, oldPrice: null,
      description: 'Dizə qədər uzanan, təkcərgə düyməli klassik palto. Kostyumla da, cinslə də uyğunlaşır.',
      images: [full('1667842420679-718ed22a0b50'), detail('1667842420679-718ed22a0b50', .48, .62, 1.6)],
      availableSizes: ['S', 'M', 'L', 'XL'], availableColors: ['camel', 'black'], isNew: false, isFeatured: false },
    { id: 16, name: 'Tünd yaşıl yun palto', category: 'jackets', gender: 'men', price: 219, oldPrice: 310,
      description: 'Sadə xətli, düz biçimli palto. Daxili cibi və tam astarı var.',
      images: [full('1675408824613-27a7e7b8d475'), detail('1675408824613-27a7e7b8d475', .5, .55, 1.6)],
      availableSizes: ['M', 'L', 'XL'], availableColors: ['green'], isNew: false, isFeatured: false },
    { id: 17, name: 'Yüngül boz pencək', category: 'jackets', gender: 'men', price: 185, oldPrice: null,
      description: 'Astarsız, yumşaq çiyinli pencək. Kətan və yun qarışığı ilin böyük hissəsində rahat geyinilir.',
      images: [full('1621964275191-ccc01ef2134c'), full('1621892944059-99493252c1f4'), full('1623685307246-19d9f5534ce6')],
      availableSizes: MEN, availableColors: ['grey', 'navy'], isNew: false, isFeatured: false },

    // ---------- Kişi: Hudilər ----------
    { id: 18, name: 'Pudra rəngli hudi', category: 'hoodies', gender: 'men', price: 75, oldPrice: null,
      description: 'İç tərəfi daranmış qalın pambıqdan hudi. Kapüşonu ikiqat parçadandır, ön cibi var.',
      images: [full('1632073143817-8cd5b2165e20'), detail('1632073143817-8cd5b2165e20', .52, .6, 1.7)],
      availableSizes: MEN, availableColors: ['rose', 'grey'], isNew: false, isFeatured: true },
    { id: 19, name: 'Geniş biçimli bej hudi', category: 'hoodies', gender: 'men', price: 82, oldPrice: null,
      description: 'Aşağı salınmış çiyin xətti və geniş bədən. Sıx trikotaj formasını itirmir.',
      images: [full('1726133404525-558c43f071e4'), detail('1726133404525-558c43f071e4', .5, .62, 1.6)],
      availableSizes: MEN, availableColors: ['beige', 'black', 'green'], isNew: true, isFeatured: false },
    { id: 20, name: 'Ağ hudi', category: 'hoodies', gender: 'men', price: 55, oldPrice: 78,
      description: 'Yüngül flisdən gündəlik hudi. Qatlayaraq geyinmək üçün ideal qalınlıqdadır.',
      images: [full('1642978277577-83c6ceac4820'), full('1642978279354-d0d47730cd2b'), full('1642978278947-dc366f4375a8')],
      availableSizes: ['S', 'M', 'L', 'XL'], availableColors: ['white', 'grey'], isNew: false, isFeatured: false },

    // ---------- Qadın: Donlar ----------
    { id: 21, name: 'Qolsuz kətan don', category: 'dresses', gender: 'women', price: 115, oldPrice: null,
      description: 'A-siluetli, diz üstü kətan don. Tək başına və ya nazik köynəyin üstündən geyinilir.',
      images: [full('1747396206869-75ea57b325ce'), detail('1747396206869-75ea57b325ce', .55, .42, 1.9)],
      availableSizes: TOP, availableColors: ['beige', 'white', 'black'], isNew: true, isFeatured: true },
    { id: 22, name: 'Uzunqollu boz don', category: 'dresses', gender: 'women', price: 139, oldPrice: null,
      description: 'Belindən yüngül büzməli, uzunqollu maksi don. Yumşaq parça sərbəst düşür.',
      images: [full('1504051771394-dd2e66b2e08f'), detail('1504051771394-dd2e66b2e08f', .52, .6, 1.6)],
      availableSizes: ['XS', 'S', 'M', 'L'], availableColors: ['grey', 'cream'], isNew: false, isFeatured: false },
    { id: 23, name: 'Toxunma kəmərli ağ don', category: 'dresses', gender: 'women', price: 89, oldPrice: 128,
      description: 'Qısaqollu kətan don. Toxunma kəməri çıxarıb sərbəst biçimdə də geyinə bilərsiniz.',
      images: [full('1789110520302-3df8ce0410f0'), detail('1789110520302-3df8ce0410f0', .5, .4, 1.8)],
      availableSizes: TOP, availableColors: ['white'], isNew: false, isFeatured: false },
    { id: 24, name: 'V-yaxalı qara don', category: 'dresses', gender: 'women', price: 149, oldPrice: null,
      description: 'Axıcı parçadan uzunqollu qara don. Dərin olmayan V-yaxa, düz siluet.',
      images: [full('1788456221373-b00b4fccbb28'), detail('1788456221373-b00b4fccbb28', .52, .6, 1.5)],
      availableSizes: ['XS', 'S', 'M', 'L'], availableColors: ['black', 'navy'], isNew: true, isFeatured: false },

    // ---------- Qadın: Toplar və trikotaj ----------
    { id: 25, name: 'Zolaqlı trikotaj top', category: 'tops', gender: 'women', price: 59, oldPrice: null,
      description: 'Bədənə oturan, uzunqollu nazik trikotaj. Hündür belli ətək və şalvarla yaxşı uyğunlaşır.',
      images: [full('1714207427861-9b411beca97e'), detail('1714207427861-9b411beca97e', .5, .55, 1.7)],
      availableSizes: TOP, availableColors: ['cream', 'black', 'beige'], isNew: true, isFeatured: true },
    { id: 26, name: 'Hörmə naxışlı sviter', category: 'tops', gender: 'women', price: 119, oldPrice: null,
      description: 'Hündür yaxalı, hörmə naxışlı qalın sviter. Yun qarışığı yüngül və istidir.',
      images: [full('1709920694639-81d640bc472f'), full('1709920668708-90df0211e4d0'), full('1709920680220-8ee257262056')],
      availableSizes: ['XS', 'S', 'M', 'L'], availableColors: ['black', 'cream'], isNew: false, isFeatured: true },
    { id: 27, name: 'Dik yaxalı bej sviter', category: 'tops', gender: 'women', price: 76, oldPrice: 109,
      description: 'Sərbəst qollu, dik yaxalı sviter. Manjetləri enli rezin toxunuşdandır.',
      images: [full('1573196994204-bc599c0e092e'), full('1573197191566-189b4e8481ab')],
      availableSizes: TOP, availableColors: ['beige', 'grey'], isNew: false, isFeatured: false },

    // ---------- Qadın: Köynəklər ----------
    { id: 28, name: 'Kətan bej köynək', category: 'shirts', gender: 'women', price: 88, oldPrice: null,
      description: 'Sinə cibli, düz biçimli kətan köynək. Şalvarın içinə salaraq və ya üstdən geyinmək olar.',
      images: [full('1783697862131-fb792b28091c'), full('1783697862576-52a6320c1839'), full('1783697857653-ba945c8546a6')],
      availableSizes: TOP, availableColors: ['beige', 'white'], isNew: true, isFeatured: true },
    { id: 29, name: 'Geniş ağ köynək', category: 'shirts', gender: 'women', price: 79, oldPrice: null,
      description: 'Yaxası açıq, geniş qollu pambıq köynək. Cinslə sadə və bitkin görünür.',
      images: [full('1760030995447-dcd3d5c47719'), detail('1760030995447-dcd3d5c47719', .55, .6, 1.6)],
      availableSizes: TOP, availableColors: ['white', 'rose'], isNew: false, isFeatured: false },
    { id: 30, name: 'Pudra rəngli köynək', category: 'shirts', gender: 'women', price: 62, oldPrice: 86,
      description: 'Yumşaq viskozdan klassik yaxalı köynək. Ütü tələb etməyən parça.',
      images: [full('1796764829991-20bba7b14810'), detail('1796764829991-20bba7b14810', .5, .72, 1.6)],
      availableSizes: ['XS', 'S', 'M', 'L'], availableColors: ['rose', 'white', 'black'], isNew: false, isFeatured: false },

    // ---------- Qadın: Şalvarlar ----------
    { id: 31, name: 'Geniş paçalı qara şalvar', category: 'trousers', gender: 'women', price: 105, oldPrice: null,
      description: 'Hündür belli, yerə qədər düşən geniş şalvar. Ön büzmələri silueti uzadır.',
      images: [full('1767631338127-8cd80ee2f9df'), detail('1767631338127-8cd80ee2f9df', .5, .68, 1.7)],
      availableSizes: TOP, availableColors: ['black', 'cream'], isNew: true, isFeatured: true },
    { id: 32, name: 'Kətan geniş şalvar', category: 'trousers', gender: 'women', price: 84, oldPrice: null,
      description: 'Rezin belli, qısaldılmış geniş kətan şalvar. Yüngül və nəfəs alan parça.',
      images: [full('1789110853687-71692f0e86be'), detail('1789110853687-71692f0e86be', .5, .68, 1.8)],
      availableSizes: TOP, availableColors: ['beige', 'white'], isNew: false, isFeatured: false },
    { id: 33, name: 'Zolaqlı yay şalvarı', category: 'trousers', gender: 'women', price: 54, oldPrice: 77,
      description: 'Nazik şaquli zolaqlı, axıcı viskoz şalvar. Beli rahat rezinlidir.',
      images: [full('1789110854083-e4752bded644'), detail('1789110854083-e4752bded644', .55, .6, 1.7)],
      availableSizes: ['S', 'M', 'L', 'XL'], availableColors: ['white'], isNew: false, isFeatured: false },

    // ---------- Qadın: Cinslər ----------
    { id: 34, name: 'Hündür belli düz cins', category: 'jeans', gender: 'women', price: 99, oldPrice: null,
      description: 'Hündür belli, düz paçalı cins. Elastan qatılmamış sıx denim zamanla fərdi forma alır.',
      images: [full('1598554747436-c9293d6a588f'), detail('1598554747436-c9293d6a588f', .35, .6, 1.7)],
      availableSizes: WAIST_W, availableColors: ['blue', 'black'], isNew: false, isFeatured: true },
    { id: 35, name: 'Açıq mavi klyoş cins', category: 'jeans', gender: 'women', price: 109, oldPrice: null,
      description: 'Dizdən aşağı genişlənən paça, hündür bel. Dizdəki cırıqlar əl ilə işlənib.',
      images: [full('1683126257977-5142e52acc7e'), detail('1683126257977-5142e52acc7e', .5, .62, 1.9)],
      availableSizes: WAIST_W, availableColors: ['blue'], isNew: true, isFeatured: false },
    { id: 36, name: 'Dar biçimli cins', category: 'jeans', gender: 'women', price: 65, oldPrice: 92,
      description: 'Elastik denimdən dar biçimli cins. Orta bel, klassik beş cib.',
      images: [full('1475178626620-a4d074967452'), detail('1475178626620-a4d074967452', .45, .4, 1.8)],
      availableSizes: WAIST_W, availableColors: ['blue', 'navy', 'black'], isNew: false, isFeatured: false },

    // ---------- Qadın: Gödəkçə və paltolar ----------
    { id: 37, name: 'Klassik uzun palto', category: 'jackets', gender: 'women', price: 295, oldPrice: null,
      description: 'Diz altı uzunluqda, təkcərgə düyməli yun palto. Neytral rəngi qarderobdakı hər şeylə uzlaşır.',
      images: [full('1618333452884-5c8d211ed2ad'), full('1618244972963-dbee1a7edc95'), full('1618244965061-1d27b208d6e8')],
      availableSizes: ['XS', 'S', 'M', 'L'], availableColors: ['camel', 'black'], isNew: true, isFeatured: true },
    { id: 38, name: 'Geniş biçimli qara pencək', category: 'jackets', gender: 'women', price: 179, oldPrice: null,
      description: 'Kişi biçimindən ilhamlanmış, düz çiyinli pencək. Tam astarlıdır, qolları qatlana bilir.',
      images: [full('1654512697681-8434b50096dd'), full('1654512697655-b2899afacae5')],
      availableSizes: TOP, availableColors: ['black', 'grey'], isNew: false, isFeatured: true },
    { id: 39, name: 'Boz yun palto', category: 'jackets', gender: 'women', price: 199, oldPrice: 285,
      description: 'Geniş yaxalı, ikisıra düyməli boz palto. Çiyinləri yumşaq, biçimi sərbəstdir.',
      images: [full('1666717716011-11772efecc92'), detail('1666717716011-11772efecc92', .5, .68, 1.5)],
      availableSizes: ['S', 'M', 'L'], availableColors: ['grey'], isNew: false, isFeatured: false },
    { id: 40, name: 'Tünd boz pencək', category: 'jackets', gender: 'women', price: 165, oldPrice: null,
      description: 'Belə oturan, iki düyməli pencək. Eyni parçadan şalvarla kostyum kimi geyinilir.',
      images: [full('1624468483080-ca4ccba6e27b'), detail('1624468483080-ca4ccba6e27b', .5, .68, 1.5)],
      availableSizes: TOP, availableColors: ['grey', 'black'], isNew: false, isFeatured: false }
  ];

  // Slug qaydası serverdəki SlugHelper ilə eynidir: "Qolsuz kətan don" -> "qolsuz-ketan-don"
  const FOLD = { 'ə': 'e', 'ı': 'i', 'ö': 'o', 'ü': 'u', 'ş': 's', 'ç': 'c', 'ğ': 'g' };
  const slugify = (text) => text.toLocaleLowerCase('az').replace(/[əıöüşçğ]/g, (c) => FOLD[c])
    .replace(/[^a-z0-9]+/g, '-').replace(/^-|-$/g, '');
  Fashion.products.forEach((p) => { p.slug = slugify(p.name); });
})();
