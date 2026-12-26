document.addEventListener('DOMContentLoaded', () => {
  const contactForm = document.getElementById('contactForm');
  const button = contactForm.querySelector('[type="submit"]');
  Fashion.forms.bind(contactForm, { Name: 'name', Email: 'email', Message: 'message' }, () => {
    button.disabled = true; // ikiqat göndərmə
    contactForm.submit();
  });
  window.addEventListener('pageshow', () => { button.disabled = false; });

  // Footer-dən gələn #delivery, #returns, #payment keçidləri uyğun bölməni açır
  function openTarget() {
    const target = location.hash && document.getElementById(location.hash.slice(1));
    if (target instanceof HTMLDetailsElement) { target.open = true; target.scrollIntoView(); }
  }
  window.addEventListener('hashchange', openTarget);
  openTarget();
});
