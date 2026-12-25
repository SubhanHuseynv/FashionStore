/* Kiçik ortaq köməkçilər. */
Fashion.utils = {
  /** HTML-ə yerləşdirilən mətnləri təhlükəsizləşdirir. */
  escape(value) {
    return String(value).replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
  },

  /** 1290 -> "1 290,00 AZN" (serverdəki DisplayText.Money ilə eyni) */
  price(amount) {
    return `${amount.toFixed(2).replace('.', ',').replace(/\B(?=(\d{3})+,)/g, '\u00a0')}\u00a0${Fashion.config.currency}`;
  },

  /** Səbət sətrinin kiçik şəkli; ölçüsünü server seçir. */
  thumbnail(src) {
    return `<img src="${Fashion.utils.escape(src || `${Fashion.config.assetRoot}images/placeholder.svg`)}" width="320" height="426" alt="" loading="lazy" decoding="async">`;
  },

  debounce(fn, delay) {
    let timer;
    return (...args) => { clearTimeout(timer); timer = setTimeout(() => fn(...args), delay); };
  }
};

/* localStorage sarğısı: bağlı və ya dolu olduqda səhifə dayanmır. */
Fashion.storage = {
  read(key, fallback) {
    try {
      const value = JSON.parse(localStorage.getItem(key));
      return value === null ? fallback : value;
    } catch { return fallback; }
  },
  write(key, value) {
    try { localStorage.setItem(key, JSON.stringify(value)); } catch { /* saxlanmadı, sessiya davam edir */ }
  }
};
