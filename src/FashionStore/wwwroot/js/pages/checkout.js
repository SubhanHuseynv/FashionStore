/* Çatdırılma üsulu şəhərdən asılıdır. Məbləğləri server hesablayıb data atributlarına yazır, burada yalnız göstərilir. */
document.addEventListener('DOMContentLoaded', () => {
  const { forms } = Fashion;
  const el = (id) => document.getElementById(id);
  const form = el('checkoutForm');
  if (!form) return;
  const city = form.elements.City;
  const submit = form.querySelector('[type="submit"]');

  function showDelivery() {
    const { method } = city.selectedOptions[0].dataset;
    form.querySelectorAll('[name="DeliveryMethod"]').forEach((option) => {
      option.checked = option.value === method;
      option.disabled = !option.checked;
      if (!option.checked) return;
      el('shippingCost').textContent = option.dataset.feeText;
      el('total').textContent = option.dataset.totalText;
      el('seenDeliveryFee').value = option.dataset.fee;
    });
  }
  city.addEventListener('change', showDelivery);
  if (city.value) showDelivery();

  forms.bindPhoneMask(form.elements.PhoneNumber);
  // Eyni qaydalar serverdə təkrar yoxlanır
  forms.bind(form, {
    FirstName: 'name', LastName: 'name', PhoneNumber: 'phone', Email: 'email?', City: 'required', Address: 'address'
  }, () => {
    submit.disabled = true;
    form.submit();
  });
  window.addEventListener('pageshow', () => { submit.disabled = false; });
});
