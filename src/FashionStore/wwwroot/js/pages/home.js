document.addEventListener('DOMContentLoaded', async () => {
  const { ProductService, components } = Fashion;
  const el = (id) => document.getElementById(id);

  const [women, men, fresh, best] = await Promise.all([
    ProductService.getFeatured({ gender: 'women', count: 2 }),
    ProductService.getFeatured({ gender: 'men', count: 4 }),
    ProductService.getNew(10),
    ProductService.getFeatured({ count: 40 })
  ]);
  components.renderProducts(el('womenProducts'), women);
  components.renderProducts(el('menProducts'), men);
  components.renderProducts(el('newArrivals'), fresh);

  // Yuxarıdakı bölmələrdə görünənləri təkrar etmirik
  const shown = new Set([...women, ...men].map((p) => p.id));
  components.renderProducts(el('bestSellers'), best.filter((p) => !shown.has(p.id)).slice(0, 8));

  // Yenilər lenti
  const rail = el('newArrivals');
  const [prev, next] = [el('railPrev'), el('railNext')];
  const update = () => {
    prev.disabled = rail.scrollLeft <= 4;
    next.disabled = rail.scrollLeft + rail.clientWidth >= rail.scrollWidth - 4;
  };
  prev.addEventListener('click', () => rail.scrollBy({ left: -rail.clientWidth * .8 }));
  next.addEventListener('click', () => rail.scrollBy({ left: rail.clientWidth * .8 }));
  rail.addEventListener('scroll', update, { passive: true });
  window.addEventListener('resize', update);
  update();
});
