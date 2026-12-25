/* Yenilər lentinin düymələri. */
document.addEventListener('DOMContentLoaded', () => {
  const el = (id) => document.getElementById(id);
  const rail = el('newArrivals');
  if (!rail) return;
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
