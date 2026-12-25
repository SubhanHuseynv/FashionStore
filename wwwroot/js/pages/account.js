document.addEventListener('DOMContentLoaded', () => {
  const tabs = [...document.querySelectorAll('[role="tab"]')];

  function select(tab, focus) {
    tabs.forEach((t) => {
      const active = t === tab;
      t.setAttribute('aria-selected', String(active));
      t.tabIndex = active ? 0 : -1;
      document.getElementById(t.getAttribute('aria-controls')).hidden = !active;
    });
    if (focus) tab.focus();
  }
  tabs.forEach((tab, i) => {
    tab.addEventListener('click', () => select(tab));
    tab.addEventListener('keydown', ({ key }) => {
      if (key === 'ArrowRight' || key === 'ArrowLeft') select(tabs[(i + 1) % tabs.length], true);
    });
  });
  if (location.hash === '#register') select(tabs[1]);

  // Autentifikasiya backend mərhələsindədir: form yalnız yoxlanır, şifrə heç yerdə saxlanmır.
  const notice = (data, form) => {
    form.querySelector('.form-status').textContent = 'Demo rejimi: form düzgün doldurulub. Hesablar backend qoşulandan sonra aktiv olacaq.';
  };
  Fashion.forms.bind(document.getElementById('loginForm'), { Email: 'email', Password: 'required' }, notice);
  Fashion.forms.bind(document.getElementById('registerForm'), {
    FirstName: 'name', LastName: 'name', Email: 'email', PhoneNumber: 'phone', Password: 'password',
    ConfirmPassword: (value, form) => value === form.elements.Password.value || 'Şifrələr eyni deyil.'
  }, notice);
  Fashion.forms.bindPhoneMask(document.querySelector('#registerForm [name="PhoneNumber"]'));
});
