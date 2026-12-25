/* Qrafiklərin ipucusu: siçan və ya sol/sağ ox düymələri ilə. Eyni dəyərlər səhifədəki cədvəldə də var. */
(function () {
  const charts = document.querySelectorAll('[data-chart]');
  if (!charts.length) return;

  const tooltip = document.createElement('div');
  tooltip.className = 'tooltip';
  tooltip.hidden = true;
  const value = document.createElement('strong');
  const label = document.createElement('span');
  tooltip.append(value, label);
  document.body.append(tooltip);

  let active = null;
  function show(slot) {
    if (active === slot) return;
    active?.classList.remove('is-active');
    active = slot;
    tooltip.hidden = !slot;
    if (!slot) return;
    slot.classList.add('is-active');
    value.textContent = slot.dataset.value;
    label.textContent = slot.dataset.label;
    const box = slot.getBoundingClientRect();
    const bar = slot.firstElementChild.getBoundingClientRect();
    const left = box.left + box.width / 2 - tooltip.offsetWidth / 2;
    tooltip.style.left = `${Math.min(Math.max(8, left), window.innerWidth - tooltip.offsetWidth - 8)}px`;
    tooltip.style.top = `${Math.max(8, bar.top - tooltip.offsetHeight - 8)}px`;
  }

  charts.forEach((chart) => {
    const slots = [...chart.querySelectorAll('.chart__slot')];
    chart.addEventListener('pointermove', (event) => show(event.target.closest('.chart__slot')));
    chart.addEventListener('pointerleave', () => show(null));
    chart.addEventListener('blur', () => show(null));
    chart.addEventListener('keydown', (event) => {
      const step = { ArrowLeft: -1, ArrowRight: 1 }[event.key];
      if (event.key === 'Escape') show(null);
      if (!step) return;
      event.preventDefault();
      const index = slots.indexOf(active);
      show(slots[index < 0 ? (step > 0 ? 0 : slots.length - 1) : Math.min(Math.max(0, index + step), slots.length - 1)]);
    });
  });
  window.addEventListener('scroll', () => show(null), { passive: true, capture: true });
})();
