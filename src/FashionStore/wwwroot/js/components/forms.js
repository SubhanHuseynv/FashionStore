/* Form yoxlaması. Sahə adları (name) gələcək ViewModel property adlarıdır,
   data-error-for isə asp-validation-for yerini tutur. */
Fashion.forms = (function () {
  const EMAIL = /^[^\s@]+@[^\s@]+\.[^\s@]{2,}$/;

  /** Yerli nömrənin 9 rəqəmi: "+994 50 123 45 67", "050 123 45 67" -> "501234567" */
  function phoneDigits(value) {
    return value.replace(/\D/g, '').replace(/^994/, '').replace(/^0/, '').slice(0, 9);
  }

  const rules = {
    required: (v) => v.trim() !== '' || 'Bu sahəni doldurun.',
    name: (v) => v.trim().length >= 2 || 'Ən azı 2 hərf yazın.',
    email: (v) => EMAIL.test(v.trim()) || 'E-poçtu düzgün yazın, məsələn: ad@mail.az',
    phone: (v) => /^(10|12|50|51|55|60|70|77|99)\d{7}$/.test(phoneDigits(v)) || 'Nömrəni düzgün yazın, məsələn: +994 50 123 45 67',
    address: (v) => v.trim().length >= 8 || 'Küçə, bina və mənzili yazın.',
    password: (v) => v.length >= 8 || 'Şifrə ən azı 8 simvol olmalıdır.',
    message: (v) => v.trim().length >= 10 || 'Mesajı bir az ətraflı yazın (ən azı 10 simvol).'
  };

  function showError(form, name, message) {
    const input = form.elements[name];
    const slot = form.querySelector(`[data-error-for="${name}"]`);
    if (!slot) return;
    slot.id = slot.id || `${form.id}-${name}-error`;
    slot.textContent = message;
    input.setAttribute('aria-invalid', String(Boolean(message)));
    if (message) input.setAttribute('aria-describedby', slot.id);
    else input.removeAttribute('aria-describedby');
  }

  /**
   * schema: { FieldName: 'ruleName' (boş ola bilərsə 'ruleName?') | (value, form) => true | 'xəta mətni' }
   * onValid(data, form) yalnız bütün sahələr düzgün olanda çağırılır.
   */
  function bind(form, schema, onValid) {
    if (!form) return;
    const check = (name) => {
      const optional = String(schema[name]).endsWith('?');
      const rule = typeof schema[name] === 'string' ? rules[schema[name].replace('?', '')] : schema[name];
      const value = form.elements[name].value;
      const result = value.trim() === '' ? optional || rules.required(value) : rule(value, form);
      showError(form, name, result === true ? '' : result);
      return result === true;
    };

    form.addEventListener('submit', (event) => {
      event.preventDefault();
      const invalid = Object.keys(schema).filter((name) => !check(name));
      if (invalid.length) { form.elements[invalid[0]].focus(); return; }
      onValid(Object.fromEntries(new FormData(form)), form);
    });
    // Səhv göstərilibsə, istifadəçi düzəltdikcə yenilənir
    form.addEventListener('input', ({ target }) => {
      if (schema[target.name] && target.getAttribute('aria-invalid') === 'true') check(target.name);
    });
  }

  /** Telefonu yazıldıqca +994 50 123 45 67 formatına salır. */
  function bindPhoneMask(input) {
    if (!input) return;
    input.addEventListener('input', () => {
      if (input.selectionStart !== input.value.length) return; // ortada düzəliş edilir
      const typed = input.value.replace(/\D/g, '');
      if ('994'.startsWith(typed) && input.value.startsWith('+')) return;
      const d = phoneDigits(input.value);
      input.value = d ? ['+994', d.slice(0, 2), d.slice(2, 5), d.slice(5, 7), d.slice(7, 9)].filter(Boolean).join(' ') : '';
    });
  }

  return { bind, bindPhoneMask };
})();
