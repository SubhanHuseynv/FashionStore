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

/* Silmə təsdiqi, faylların ilkin yoxlaması və təkrar göndərmənin qarşısı. Qaydaların hamısı serverdə də yoxlanır. */
(function () {
  document.addEventListener('change', (event) => {
    const input = event.target;
    if (!input.matches('input[type=file][data-max-mb]')) return;
    const files = [...input.files];
    const maxFiles = Number(input.dataset.maxFiles || 1);
    let error = '';
    if (files.length > maxFiles) error = `Bir dəfəyə ən çoxu ${maxFiles} şəkil seçin.`;
    else if (files.some((file) => file.size > input.dataset.maxMb * 1024 * 1024)) error = `Hər şəkil ən çoxu ${input.dataset.maxMb} MB ola bilər.`;
    input.setCustomValidity(error);
    if (error) input.reportValidity();
  });

  document.addEventListener('submit', (event) => {
    const form = event.target;
    if (form.dataset.sent || (form.dataset.confirm && !window.confirm(form.dataset.confirm))) {
      event.preventDefault();
      return;
    }
    if (form.method === 'post') form.dataset.sent = 'true';
  });
  // "Geri" düyməsi ilə qayıdanda formalar yenidən işləsin
  window.addEventListener('pageshow', () => document.querySelectorAll('form[data-sent]').forEach((form) => delete form.dataset.sent));
})();
