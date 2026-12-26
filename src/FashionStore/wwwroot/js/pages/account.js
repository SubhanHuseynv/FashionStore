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
  if (location.hash === '#register' && tabs.length) select(tabs[1]);

  // Brauzer yoxlaması yalnız rahatlıq üçündür, eyni qaydalar serverdə təkrar yoxlanır.
  const send = (data, form) => {
    form.querySelector('[type="submit"]').disabled = true; // ikiqat göndərmə
    form.submit();
  };
  const samePassword = (value, form) => value === form.elements.Password.value || 'Şifrələr eyni deyil.';
  const bind = (id, schema) => Fashion.forms.bind(document.getElementById(id), schema, send);
  bind('loginForm', { Email: 'email', Password: 'required' });
  bind('registerForm', {
    FirstName: 'name', LastName: 'name', Email: 'email', PhoneNumber: 'phone', Password: 'password', ConfirmPassword: samePassword
  });
  bind('confirmForm', { Password: 'required' });
  bind('forgotForm', { Email: 'email' });
  bind('resetForm', { Password: 'password', ConfirmPassword: samePassword });
  bind('profileForm', { FirstName: 'name', LastName: 'name', PhoneNumber: 'phone', Address: 'address?' });
  bind('passwordForm', { CurrentPassword: 'required', Password: 'password', ConfirmPassword: samePassword });
  document.querySelectorAll('#registerForm [name="PhoneNumber"], #profileForm [name="PhoneNumber"]').forEach(Fashion.forms.bindPhoneMask);

  // Geri düyməsi ilə qayıdanda düymə yenidən aktiv olsun
  window.addEventListener('pageshow', () => document.querySelectorAll('.account [type="submit"]').forEach((b) => { b.disabled = false; }));
});
