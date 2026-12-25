/* Məhsul sorğuları. Bütün metodlar Promise qaytarır:
   backend hazır olanda gövdələri fetch('/api/products?...') ilə əvəz etmək kifayətdir. */
Fashion.ProductService = (function () {
  const all = () => Fashion.products;

  // Azərbaycan hərfləri ilə və onlarsız axtarış ("köynək" = "koynek")
  const FOLD = { 'ə': 'e', 'ı': 'i', 'ö': 'o', 'ü': 'u', 'ş': 's', 'ç': 'c', 'ğ': 'g' };
  const normalize = (text) => text.toLocaleLowerCase('az').replace(/[əıöüşçğ]/g, (c) => FOLD[c]).replace(/i̇/g, 'i');

  const searchText = (p) => normalize([
    p.name, p.description, Fashion.categories[p.category].name, Fashion.genders[p.gender],
    ...p.availableColors.map((c) => Fashion.colors[c].name)
  ].join(' '));

  const sorters = {
    'newest': (a, b) => (b.isNew - a.isNew) || (b.id - a.id),
    'price-asc': (a, b) => a.price - b.price,
    'price-desc': (a, b) => b.price - a.price
  };

  function matches(p, f) {
    const terms = normalize(f.q || '').split(/\s+/).filter(Boolean);
    const text = terms.length ? searchText(p) : '';
    return (!f.gender || p.gender === f.gender)
      && (!f.categories?.length || f.categories.includes(p.category))
      && (!f.sizes?.length || f.sizes.some((s) => p.availableSizes.includes(s)))
      && (!f.colors?.length || f.colors.some((c) => p.availableColors.includes(c)))
      && (f.minPrice == null || p.price >= f.minPrice)
      && (f.maxPrice == null || p.price <= f.maxPrice)
      && (!f.onlyNew || p.isNew)
      && (!f.onlySale || p.oldPrice !== null)
      && terms.every((t) => text.includes(t));
  }

  return {
    /** Filter + sıralama + səhifələmə. */
    async search(filter = {}) {
      const pageSize = filter.pageSize || Fashion.config.pageSize;
      const found = all().filter((p) => matches(p, filter)).sort(sorters[filter.sort] || sorters.newest);
      const totalPages = Math.max(1, Math.ceil(found.length / pageSize));
      const page = Math.min(Math.max(1, filter.page || 1), totalPages);
      return { items: found.slice((page - 1) * pageSize, page * pageSize), totalCount: found.length, totalPages, page };
    },

    async getBySlug(slug) {
      return all().find((p) => p.slug === slug) || null;
    },

    async getByIds(ids) {
      return ids.map((id) => all().find((p) => p.id === Number(id))).filter(Boolean);
    },

    async getNew(count) {
      return all().filter((p) => p.isNew).sort(sorters.newest).slice(0, count);
    },

    async getFeatured({ gender, count }) {
      return all().filter((p) => p.isFeatured && (!gender || p.gender === gender)).slice(0, count);
    },

    /** Əvvəl eyni kateqoriya, sonra eyni cins üzrə digər məhsullar. */
    async getRelated(product, count) {
      return all()
        .filter((p) => p.id !== product.id && p.gender === product.gender)
        .sort((a, b) => (b.category === product.category) - (a.category === product.category))
        .slice(0, count);
    }
  };
})();
