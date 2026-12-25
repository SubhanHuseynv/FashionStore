document.addEventListener('DOMContentLoaded', () => {
  Fashion.forms.bind(document.getElementById('contactForm'), { Name: 'name', Email: 'email', Message: 'message' }, (data, form) => {
    // Backend-də: POST /Home/Contact
    form.reset();
    form.querySelector('.form-status').textContent = 'Demo rejimi: form düzgün doldurulub. Mesajlar backend qoşulandan sonra göndəriləcək.';
  });

  // Footer-dən gələn #delivery, #returns, #payment keçidləri uyğun bölməni açır
  function openTarget() {
    const target = location.hash && document.getElementById(location.hash.slice(1));
    if (target instanceof HTMLDetailsElement) { target.open = true; target.scrollIntoView(); }
  }
  window.addEventListener('hashchange', openTarget);
  openTarget();
});
